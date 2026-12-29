using Humanizer;
using OllamaSharp;
using XenoAtom.Terminal;

const string OllamaBaseUrl = "https://example.com";
using var ollama = new OllamaApiClient(OllamaBaseUrl);

try
{
    var models = await ollama.ListLocalModelsAsync();
    foreach(var m in models.OrderByDescending(x => x.ModifiedAt))
    {
        var size = m.Size.Bytes().Humanize();
        Terminal.WriteLine(
            $"Model: {m.Name}, Size: {size}");
    }

    return 0;
}
catch (HttpRequestException ex)
{
    Terminal.WriteLine($"Error connecting to Ollama API: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
        [cyan][HINT][/]: Make sure the Ollama API is running and accessible at [bold]{OllamaBaseUrl}[/].
        """);
    return 1;
}