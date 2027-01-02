using System.Diagnostics;
using System.Text.RegularExpressions;
using Humanizer;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using XenoAtom.Terminal;
using XenoAtom.Terminal.UI;
using XenoAtom.Terminal.UI.Controls;

const int DefaultTimeoutSeconds = 100;
const string UriString = "http://127.0.0.1:11434";
const string model = Models.Qwen;
const string contextSizeKey = "num_ctx";

using var http = new HttpClient();
http.BaseAddress = new Uri(UriString);

// Use default, change for testing.
http.Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds); 

using var ollama = new OllamaApiClient(http, model);

return await LoopAsync(ollama, ollama, CancellationToken.None);

static void HandleConnectionFailure(Exception ex)
{
    Terminal.WriteLine($"Error connecting to Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"Please make sure Ollama is running and accessible at [bold]{UriString}[/]");
    Terminal.WriteMarkupLine("This turn is [bold]not[/] remembered.");
}

static void HandleUnexpectedAnswer(Exception ex, ChatOptions options)
{
    Terminal.WriteLine($"Unexpected answer: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
         Something answered at this address, but it returned an error. 
         Please validate that Ollama is running at [bold]{UriString}[/] and ensure that the model [bold]{options.ModelId}[/] is available.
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

static async Task HandleListModelsAsync(
    IOllamaApiClient ollama,
    CancellationToken cancellationToken)
{
    var models = await ollama
        .ListLocalModelsAsync(cancellationToken);

    var table = new Table(["Model", "Size"]);
    foreach (var m in models)
    {
        var model = m.ModelName ?? "<unknown>";
        var size = m.Size.Bytes().Humanize();
        table.AddRow(model, size);
    }
    
    Terminal.Write(table);
}

static bool TryParseRawCommand(string command, out RawCommand rawCommand)
{
    rawCommand = default;

    if (string.IsNullOrWhiteSpace(command))
    {
        return false;
    }

    if (!command.StartsWith('/'))
    {
        return false;
    }

    var args = command
        .Trim('/')
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Trim())
        .ToArray();

    rawCommand = new RawCommand(args[0], args[1..]);
    
    return true;
}

static bool TryParseCommand(string input, out Command command)
{
    command = default;
    
    if (!TryParseRawCommand(input, out var rawCommand))
    {
        return false;
    }
    
    command = (rawCommand.CommandName, rawCommand.Args) switch
    {
        var (commandName, _) when (string.IsNullOrWhiteSpace(commandName)) =>
            new EmptyCommand(),
        ("exit", _) or ("quit", _) => 
            new ExitCommand(),
        ("history", _) => new HistoryCommand(),
        ("model", [var modelName]) =>
            new SetModelCommand(modelName),
        ("model", []) =>
            new ShowModelsCommand(),
        ("context", [var contextSize]) =>
            new SetContextCommand(contextSize),
        ("context", []) =>
            new ShowContextCommand(),
        ("system", []) =>
            new ShowSystemPromptCommand(),
        ("system", var args) when (args.Length > 0) =>
            new SetSystemPromptCommand(string.Join(' ', args)),
        ("show-parameters", _) =>
            new ShowParametersCommand(),
        var (commandName, _) => 
            new UnknownCommand(commandName),
    };
    
    return true;
}

static async Task HandleSetModelAsync(
    IOllamaApiClient ollama,
    string modelName,
    ChatOptions chatOptions,
    CancellationToken cancellationToken)
{
    var models = await ollama
        .ListLocalModelsAsync(cancellationToken);

    var needle = models
        .Select(x => x.ModelName)
        .FirstOrDefault(x => x == modelName);

    if (needle is null)
    {
        Terminal.WriteMarkupLine($"Model [bold]{modelName}[/] not found.");
        Terminal.WriteLine($"Make sure the model is available with `ollama run {modelName}`.");
        return;
    }
    
    chatOptions.ModelId = modelName;
    Terminal.WriteMarkupLine($"Model set to [bold]{modelName}[/].");
}

static async Task HandleShowContextCommand(
    IOllamaApiClient ollama,
    ChatOptions chatOptions,
    CancellationToken cancellationToken)
{
    var running = await ollama
        .ListRunningModelsAsync(cancellationToken);
    
    var needle = running.FirstOrDefault(x => x.ModelName == chatOptions.ModelId);
    if (needle is not null)
    {
        Terminal.WriteMarkupLine(
            $"Context size is [bold]{needle.ContextLength}[/] ([cyan]running model[/]).");
        return;
    }
    
    if (chatOptions.AdditionalProperties is not null)
    {
        if (chatOptions
            .AdditionalProperties
            .TryGetValue(contextSizeKey, out var contextSize))
        {
            Terminal.WriteMarkupLine(
                $"Context size is [bold]{contextSize}[/] ([cyan]chat properties[/]).");
            return;
        }
    }

    var showModelRequest = new ShowModelRequest
    {
        Model = chatOptions.ModelId,
    };
    
    var showModelResponse = await ollama
        .ShowModelAsync(showModelRequest, cancellationToken);
    
    var parameters = showModelResponse.Parameters;
    if (!string.IsNullOrWhiteSpace(parameters))
    {
        var match = Regex.Match(
            parameters, 
            @"^\s*num_ctx\s+(\d+)", 
            RegexOptions.Multiline);

        if (match.Success && int.TryParse(match.Groups[1].ValueSpan, out var numCtx))
        {
            // Console.WriteLine(numCtx); // 2048
            Terminal.WriteMarkupLine(
                $"Context size is [bold]{numCtx}[/] ([cyan]model parameters[/]).");
            return;
        }
    }

    var envContextLength = Environment
        .GetEnvironmentVariable("OLLAMA_CONTEXT_LENGTH");
    if (!string.IsNullOrWhiteSpace(envContextLength))
    {
        Terminal.WriteMarkupLine(
            $"Context size is [bold]{envContextLength}[/] ([cyan]environment variable[/]).");
        return;     
    }

    Terminal.WriteLine("Unable to determine context size.");
    Terminal.WriteLine(
        "Ollama will use the settings as configured in it's GUI (settings) or pick a value based on VRAM (automatic).");
}

static void HandleSetContextCommand(
    ChatOptions options,
    string value)
{
    if (value is "default")
    {
        options.AddOllamaOption(OllamaOption.NumCtx, null);
        Terminal.WriteLine("Request context size cleared.");
        return;
    }
    
    if(!int.TryParse(value, out var numCtx) || numCtx <= 0)
    {
        Terminal.WriteLine("Invalid context size.");
        Terminal.WriteLine("Context size must be a positive integer.");
        return;
    }

    options.AddOllamaOption(OllamaOption.NumCtx, numCtx);
    Terminal.WriteMarkupLine($"Request context size set to [bold]{numCtx}[/].");
}

static async Task HandleShowParametersCommand(
    IOllamaApiClient ollama,
    ChatOptions chatOptions,
    CancellationToken cancellationToken)
{
    var showModelRequest = new ShowModelRequest
    {
        Model = chatOptions.ModelId,
    };
    
    var showModelResponse = await ollama.ShowModelAsync(
        showModelRequest, 
        cancellationToken);
    
    Terminal.WriteLine(showModelResponse.Parameters);
}

static async Task HandleShowSystemPromptCommand(
    IOllamaApiClient ollama,
    ChatOptions chatOptions,
    CancellationToken cancellationToken)
{
    if (chatOptions.Instructions?.Length > 0)
    {
        var prompt = string.Join("\n", chatOptions.Instructions);
        Terminal.WriteLine(prompt);
        Terminal.WriteMarkupLine("System prompt from [cyan]instructions[/].");
        return;
    }
    
    var showModelRequest = new ShowModelRequest
    {
        Model = chatOptions.ModelId,
    };

    var showModelResponse = await ollama.ShowModelAsync(
        showModelRequest, 
        cancellationToken);

    if (!string.IsNullOrEmpty(showModelResponse.System))
    {
        Terminal.WriteLine(showModelResponse.System);
        Terminal.WriteMarkupLine("System prompt from [cyan]model file[/].");
        return;
    }

    Terminal.WriteLine("No system prompt found.");
}

static void HandleSetSystemPromptCommand(
    ChatOptions chatOptions,
    string value)
{
    if (value is "default")
    {
        chatOptions.Instructions = null;
        Terminal.WriteLine("Request system prompt cleared.");
        return;
    }
    
    chatOptions.Instructions = value;
}

static async Task<int> LoopAsync(
    IOllamaApiClient ollama,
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
    
    top: while (true)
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
            
            if (TryParseCommand(prompt, out var cmd))
            {
                switch (cmd)
                {
                    case ExitCommand:
                        break top;
                    case HistoryCommand:
                        WriteHistory(messages);
                        continue top;
                    case ShowModelsCommand:
                        await HandleListModelsAsync(
                            ollama, 
                            cancellationToken);
                        continue top;
                    case SetModelCommand(var modelId):
                        await HandleSetModelAsync(
                            ollama, 
                            modelId, 
                            chatOptions, 
                            cancellationToken);
                        continue top;
                    case ShowContextCommand:
                        await HandleShowContextCommand(
                            ollama, 
                            chatOptions, 
                            cancellationToken);
                        continue top;
                    case SetContextCommand(var numCtx):
                        HandleSetContextCommand(
                            chatOptions, 
                            numCtx);
                        continue top;
                    case ShowSystemPromptCommand:
                        await HandleShowSystemPromptCommand(
                            ollama, 
                            chatOptions, 
                            cancellationToken);
                        continue;
                    case SetSystemPromptCommand(var value):
                        HandleSetSystemPromptCommand(
                            chatOptions, 
                            value);
                        continue top;
                    case ShowParametersCommand:
                        await HandleShowParametersCommand(
                            ollama, 
                            chatOptions, 
                            cancellationToken);
                        continue top;
                    case UnknownCommand(var commandName):
                        Terminal.WriteMarkupLine(
                            $"Unknown command [bold]{commandName}[/].");
                        continue top;
                    case EmptyCommand:
                        continue top;
                    case var _:
                        // Unmatched commands are a programming error.
                        throw new InvalidOperationException($"Unknown command: {cmd}");
                }
            }
            
            var user = new ChatMessage(ChatRole.User, prompt);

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
            HandleUnexpectedAnswer(ex, chatOptions);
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

internal record struct RawCommand(
    string CommandName,
    string[] Args);

internal record struct UnknownCommand(string CommandName);

internal record struct ExitCommand;

internal record struct EmptyCommand;

internal record struct HistoryCommand;

internal record struct ShowModelsCommand;

internal record struct SetModelCommand(string ModelName);

internal record struct ShowContextCommand;

internal record struct SetContextCommand(string Context);

internal record struct ShowSystemPromptCommand;

internal record struct SetSystemPromptCommand(string Prompt);

internal record struct ShowParametersCommand;

internal union Command(
    UnknownCommand,
    EmptyCommand,
    ExitCommand,
    HistoryCommand,
    SetModelCommand,
    ShowModelsCommand,
    SetContextCommand,
    ShowContextCommand,
    SetSystemPromptCommand,
    ShowSystemPromptCommand,
    ShowParametersCommand);