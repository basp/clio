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
    const string chatMessage = "Write me a short sentence about a duck.";
    
    var isFirstUpdate = true;
    var timeToFirstUpdate = "unknown";
    List<ChatResponseUpdate> updates = [];

    var chunks =
        chatClient.GetStreamingResponseAsync(chatMessage);
    
    await foreach (var update in chunks)
    {
        if (isFirstUpdate)
        {
            timeToFirstUpdate = stopwatch.Elapsed.Humanize(precision: 2);
            isFirstUpdate = false;
        }
        
        var usage = update.Contents.OfType<UsageContent>().FirstOrDefault();
        if (usage is not null)
        {
            Terminal.WriteLine(usage.ToString());
        }
        
        Terminal.Write(update.Text);
        updates.Add(update);
    }
    
    var response = updates.ToChatResponse();
    var totalTokenCount = 
        response.Usage?.TotalTokenCount?.ToString() ?? "unknown";
    var duration = stopwatch.Elapsed.Humanize(precision: 2);
    Terminal.WriteLine(response.Text);
    Terminal.WriteMarkupLine($"First update  : [bold]{timeToFirstUpdate}[/]");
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

// Selection of models for testing, so we can easily switch between them.
internal static class Models
{
    public const string Smoll = "smollm2:135m";
    public const string Qwen = "qwen3.5:4b";
}

internal static class Extensions
{
    public static ChatResponse ToChatResponse(this IList<ChatResponseUpdate> updates)
    {
        var lastUpdate = updates.Last();
        var totalTokenCount = updates
            .SelectMany(x => x.Contents.OfType<UsageContent>())
            .Sum(x => x.Details.TotalTokenCount);
        return new ChatResponse()
        {
            FinishReason = lastUpdate.FinishReason,
            Usage = new UsageDetails()
            {
                TotalTokenCount = totalTokenCount,
            },
        };
    }
}