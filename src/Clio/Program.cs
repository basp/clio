using System.Diagnostics;
using Humanizer;
using Microsoft.Extensions.AI;
using OllamaSharp;
using XenoAtom.Terminal;
using XenoAtom.Terminal.UI;

const int DefaultTimeoutSeconds = 100;
const string UriString = "http://127.0.0.1:11434";
const string model = Models.Qwen;

using var http = new HttpClient();
http.BaseAddress = new Uri(UriString);

// Use default, change for testing.
http.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds); 

using IChatClient chatClient = new OllamaApiClient(http, model);

return await LoopAsync(chatClient, CancellationToken.None);

static IEnumerable<ChatMessage> Normalize(IEnumerable<ChatMessage> messages)
{
    return messages
        .GroupBy(m => (m.Role, m.Contents))
        .Select(g => new ChatMessage(
            g.Key.Role, 
            g.Key.Contents));
}

static int HandleConnectionFailure(Exception ex)
{
    Terminal.WriteLine($"Error connecting to Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"Please make sure Ollama is running and accessible at [bold]{UriString}[/]");
    return 1;
}

static int HandleUnexpectedAnswer(Exception ex)
{
    Terminal.WriteLine($"Unexpected answer: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
         Something answered at this address, but it returned an error. 
         Please validate that Ollama is running at [bold]{UriString}[/] and ensure that the model [bold]{model}[/] is available.
         """);
    return 1;
}

static int HandleTaskCancelled(Exception ex)
{
    Terminal.WriteLine(
        "The Ollama client timed out before the model could respond.");
    Terminal.WriteLine(
        "Consider increasing the timeout, editing your prompt, or using a different model.");
    return 1;
}

static int HandleIOError(Exception ex)
{
    // When this happens we are most likely in the middle of streaming.
    // Print blank lines to clearly separate the error message from the previous output.
    Terminal.WriteLine();
    Terminal.WriteLine();
    Terminal.WriteMarkupLine($"The Ollama client encountered an IO error while communicating with the model: [bold]{ex.Message}[/]");
    Terminal.WriteLine("The answer is most likely incomplete.");
    return 1;
}

static int HandleOperationCancelled(Exception ex)
{
    Terminal.WriteLine();
    Terminal.WriteLine();
    Terminal.WriteMarkupLine($"The Ollama client was cancelled before the model could respond: [bold]{ex.Message}[/]");
    return 1;
}

static void WriteMetrics(
    TimeSpan? timeToFirstUpdate,
    TimeSpan? timeToFirstText,
    TimeSpan duration,
    ChatResponse chatResponse)
{
    var timeToFirstUpdateString = timeToFirstUpdate?.Humanize(precision: 2);
    var timeToFirstTextString = timeToFirstText?.Humanize(precision: 2);
    var durationString = duration.Humanize(precision: 2);
    var totalTokenCountString = 
        chatResponse.Usage?.TotalTokenCount?.ToString() ?? "unknown";
    var inputTokenCountString =
        chatResponse.Usage?.InputTokenCount?.ToString() ?? "unknown";
    var outputTokenCountString =
        chatResponse.Usage?.OutputTokenCount?.ToString() ?? "unknown";
    var thinkingTimeString = 
        timeToFirstText?
            .Subtract(timeToFirstUpdate ?? TimeSpan.Zero)
            .Humanize(precision: 2);
    
    Terminal.WriteMarkupLine($"First update  : [bold]{timeToFirstUpdateString}[/]");
    Terminal.WriteMarkupLine($"First text    : [bold]{timeToFirstTextString}[/]");
    Terminal.WriteMarkupLine($"Thinking time : [bold]{thinkingTimeString}[/]");
    Terminal.WriteMarkupLine($"Finish reason : [bold]{chatResponse.FinishReason}[/]");
    Terminal.WriteMarkupLine($"Input tokens  : [bold]{inputTokenCountString}[/]");
    Terminal.WriteMarkupLine($"Output tokens : [bold]{outputTokenCountString}[/]");
    Terminal.WriteMarkupLine($"Tokens used   : [bold]{totalTokenCountString}[/]");
    Terminal.WriteMarkupLine($"Duration      : [bold]{durationString}[/]");
}

// static void WriteHistory(IList<ChatMessage> messages)
// {
//     foreach (var message in messages)
//     {
//         Terminal.WriteMarkupLine($"[bold]{message.Role}[/]: {message.Text}");
//     }
// }

static async Task<int> LoopAsync(
    IChatClient chatClient,
    CancellationToken cancellationToken)
{
    var promptOptions = new TerminalReadLineOptions
    {
        Prompt = "> ",
        Echo = true,
    };

    var chatOptions = new ChatOptions
    {
        ModelId = model,
    };
    
    var messages = new List<ChatMessage>();
    
    while (true)
    {
        try
        {
            var prompt = await Terminal.ReadLineAsync(
                promptOptions,
                cancellationToken);

            if (string.IsNullOrWhiteSpace(prompt))
            {
                // Ignore empty prompts.
                continue;
            }
        
            prompt = prompt.Trim();
        
            if (prompt is "/exit")
            {
                // Exit normally.
                break;
            }

            if (prompt is "/quit")
            {
                // Exit normally.
                break;
            }
        
            var stopwatch = Stopwatch.StartNew();
        
            var user = new ChatMessage(ChatRole.User, prompt);
            messages.Add(user);

            var turnResult = await OneTurnAsync(
                chatClient,
                [.. Normalize(messages)],
                chatOptions, stopwatch, cancellationToken);
            
            Terminal.WriteLine();
            WriteMetrics(
                turnResult.TimeToFirstUpdate,
                turnResult.TimeToFirstText,
                turnResult.Duration,
                turnResult.ChatResponse);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null)
        {
            HandleConnectionFailure(ex);
        }
        catch (HttpRequestException ex)
        {
            HandleUnexpectedAnswer(ex);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            HandleTaskCancelled(ex);
        }
        catch (IOException ex)
        {
            HandleIOError(ex);
        }
        catch (OperationCanceledException ex)
        {
            HandleOperationCancelled(ex);
        }
    }

    return 0;
}

static async Task<TurnResult> OneTurnAsync(
    IChatClient chatClient,
    IList<ChatMessage> history,
    ChatOptions chatOptions,
    Stopwatch stopwatch,
    CancellationToken cancellationToken)
{
    var isFirstUpdate = true;
    var isFirstTextUpdate = true;
    TimeSpan? timeToFirstUpdate = null;
    TimeSpan? timeToFirstText = null;
    
    List<ChatResponseUpdate> updates = [];
 
    var chunks = chatClient
        .GetStreamingResponseAsync(
            history,
            chatOptions,
            cancellationToken);
    
    await foreach (var update in chunks)
    {
        if (isFirstUpdate)
        {
            timeToFirstUpdate = stopwatch.Elapsed;
            isFirstUpdate = false;
        }

        if (!string.IsNullOrWhiteSpace(update.Text))
        {
            if (isFirstTextUpdate)
            {
                timeToFirstText = stopwatch.Elapsed;
                isFirstTextUpdate = false;
                Terminal.WriteLine();
                Terminal.WriteLine("---");
            }
        }
        
        Terminal.Write(update.Text);

            
        var reasoning = update
            .Contents
            .OfType<TextReasoningContent>();

        foreach (var thought in reasoning)
        {
            Terminal.Write(thought.Text);
        }
            
        updates.Add(update);
    }
        
    Terminal.WriteLine();
    Terminal.WriteLine("---");

    var duration = stopwatch.Elapsed;
    var chatResponse = updates.ToChatResponse();
    return new TurnResult(
        timeToFirstUpdate,
        timeToFirstText,
        chatResponse, 
        duration);
}

// Selection of models for testing, so we can easily switch between them.
internal static class Models
{
    public const string Smoll = "smollm2:135m";
    public const string Qwen = "qwen3.5:4b";
}

internal sealed record TurnResult(
    TimeSpan? TimeToFirstUpdate,
    TimeSpan? TimeToFirstText,
    ChatResponse ChatResponse,
    TimeSpan Duration);
