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

// Keeping the stopwatch for now, useful for development.
var stopwatch = Stopwatch.StartNew();

try
{
    const string chatMessage = "Write two short paragraphs about a duck.";

    var isFirstUpdate = true;
    var isFirstTextUpdate = true;
    TimeSpan? timeToFirstUpdate = null;
    TimeSpan? timeToFirstText = null;
    
    List<ChatResponseUpdate> updates = [];

    var chunks =
        chatClient.GetStreamingResponseAsync(chatMessage);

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

    var response = updates.ToChatResponse();
    var totalTokenCount = 
        response.Usage?.TotalTokenCount?.ToString() ?? "unknown";
    var duration = stopwatch.Elapsed.Humanize(precision: 2);

    Terminal.WriteLine();
    Terminal.WriteLine();
    
    var thinkingTime = timeToFirstText?.Subtract(timeToFirstUpdate ?? TimeSpan.Zero);
    
    // Metrics.
    Terminal.WriteMarkupLine($"First update  : [bold]{timeToFirstUpdate?.Humanize(precision: 2) ?? "unknown"}[/]");
    Terminal.WriteMarkupLine($"First text    : [bold]{timeToFirstText?.Humanize(precision: 2) ?? "unknown"}[/]");
    Terminal.WriteMarkupLine($"Thinking time : [bold]{thinkingTime?.Humanize(precision: 2) ?? "unknown"}[/]");
    Terminal.WriteMarkupLine($"Finish reason : [bold]{response.FinishReason}[/]");
    Terminal.WriteMarkupLine($"Tokens used   : [bold]{totalTokenCount}[/]");
    Terminal.WriteMarkupLine($"Duration      : [bold]{duration}[/]");
    
    return 0;
}
catch (HttpRequestException ex) when (ex.StatusCode is null)
{
    Terminal.WriteLine($"Error connecting to Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"Please make sure Ollama is running and accessible at [bold]{UriString}[/]");
    return 1;
}
catch (HttpRequestException ex)
{
    Terminal.WriteLine($"Unexpected answer: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
         Something answered at this address, but it returned an error. 
         Please validate that Ollama is running at [bold]{UriString}[/] and ensure that the model [bold]{model}[/] is available.
         """);
    return 1;
}
catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
{
    Terminal.WriteLine(
        "The Ollama client timed out before the model could respond.");
    Terminal.WriteLine(
        "Consider increasing the timeout, editing your prompt, or using a different model.");
    return 1;
}
catch (IOException ex)
{
    // When this happens we are most likely in the middle of streaming.
    // Print blank lines to clearly separate the error message from the previous output.
    Terminal.WriteLine();
    Terminal.WriteLine();
    Terminal.WriteMarkupLine($"The Ollama client encountered an IO error while communicating with the model: [bold]{ex.Message}[/]");
    Terminal.WriteLine("The answer is most likely incomplete.");
    return 1;
}
 
// Selection of models for testing, so we can easily switch between them.
internal static class Models
{
    public const string Smoll = "smollm2:135m";
    public const string Qwen = "qwen3.5:4b";
}
