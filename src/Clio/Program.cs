using System.Diagnostics;
using Humanizer;
using Microsoft.Extensions.AI;
using OllamaSharp;
using XenoAtom.Terminal;

const int DefaultTimeoutSeconds = 100;
const string UriString = "http://127.0.0.1:11434";
const string model = Models.Qwen;

using var http = new HttpClient();
http.BaseAddress = new Uri(UriString);

// Use default, change for testing.
http.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds); 

using IChatClient chatClient = new OllamaApiClient(http, model);

return await LoopAsync(chatClient, CancellationToken.None);

static void HandleConnectionFailure(Exception ex)
{
    Terminal.WriteLine($"Error connecting to Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"Please make sure Ollama is running and accessible at [bold]{UriString}[/]");
    Terminal.WriteMarkupLine("This turn is [bold]not[/] remembered.");
}

static void HandleUnexpectedAnswer(Exception ex)
{
    Terminal.WriteLine($"Unexpected answer: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
         Something answered at this address, but it returned an error. 
         Please validate that Ollama is running at [bold]{UriString}[/] and ensure that the model [bold]{model}[/] is available.
         """);
    Terminal.WriteMarkupLine("This turn is [bold]not[/] remembered.");
}

static void HandleTimeout(Exception ex)
{
    Terminal.WriteLine(
        $"The Ollama client timed out before the model could respond: {ex.Message}");
    Terminal.WriteLine(
        "Consider increasing the timeout, editing your prompt, or using a different model.");
    Terminal.WriteMarkupLine("This turn is [bold]not[/] remembered.");
}

static void HandleIOError(Exception ex)
{
    // When this happens we are most likely in the middle of streaming.
    // Print blank lines to clearly separate the error message from the previous output.
    Terminal.WriteLine();
    Terminal.WriteLine();
    Terminal.WriteMarkupLine($"The Ollama client encountered an IO error while communicating with the model: [bold]{ex.Message}[/]");
    Terminal.WriteLine("The answer is most likely incomplete.");
    Terminal.WriteMarkupLine("This turn is [bold]not[/] remembered.");
}

static async Task WatchForCtrlCAsync(CancellationTokenSource turn)
{
    try
    {
        await foreach (var input in Terminal.ReadEventsAsync(turn.Token))
        {
            if (input is TerminalSignalEvent)
            {
                turn.Cancel();
                return;
            }
        }
    }
    catch (OperationCanceledException) when (turn.IsCancellationRequested)
    {
        // The answer finished while we were waiting for input.
    }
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

            if (prompt is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(prompt))
            {
                // Ignore empty prompts.
                continue;
            }
        
            prompt = prompt.Trim();
            
            if (prompt is "/exit" or "/quit")
            {
                // Exit normally.
                break;
            }

            if (prompt is "/history")
            {
                WriteHistory(messages);
                continue;
            }
        
            var user = new ChatMessage(ChatRole.User, prompt);
            // messages.Add(user);

            using var turn = new CancellationTokenSource();
            var watcher = WatchForCtrlCAsync(turn);
            TurnResult turnResult;
            try
            {
                turnResult = await OneTurnAsync(
                    chatClient, 
                    [.. messages, user], 
                    chatOptions, 
                    turn.Token);
            }
            catch (OperationCanceledException) when (turn.IsCancellationRequested)
            {
                Terminal.WriteLine();
                Terminal.WriteMarkupLine(
                    "[bold]Answer stopped.[/] This turn is [bold]not[/] remembered.");
                continue;
            }
            finally
            {
                // Give the input queue back to ReadLineAsync.
                turn.Cancel();
                await watcher;
            }

            messages.Add(user);
            messages.AddRange(turnResult.ChatResponse.Messages);
            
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
            HandleTimeout(ex);
        }
        catch (IOException ex)
        {
            HandleIOError(ex);
        }
        catch (OperationCanceledException)
        {
            // We hit this clause when Ctrl+C is pressed at the prompt (i.e.
            // no answer is streaming).
            Terminal.Write("\r");
            Terminal.Clear(TerminalClearKind.Line);
        }
    }

    return 0;
}

static void WriteHistory(IEnumerable<ChatMessage> history)
{
    foreach (var message in history)
    {
        Terminal.WriteMarkupLine($"[bold]{message.Role}:[/] {message.Text}");
    }
}

static async Task<TurnResult> OneTurnAsync(
    IChatClient chatClient,
    IList<ChatMessage> history,
    ChatOptions chatOptions,
    CancellationToken cancellationToken)
{
    var stopwatch = Stopwatch.StartNew();
        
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

    // OllamaSharp can end a canceled stream *without* an exception.
    cancellationToken.ThrowIfCancellationRequested();
        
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
    public const string Clio = "clio";
    public const string Xianna = "xianna";
}

internal sealed record TurnResult(
    TimeSpan? TimeToFirstUpdate,
    TimeSpan? TimeToFirstText,
    ChatResponse ChatResponse,
    TimeSpan Duration);
