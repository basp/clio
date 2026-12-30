using Humanizer;
using OllamaSharp;
using XenoAtom.Terminal;

const string OllamaBaseUrl = "http://localhost:11434";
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
catch (HttpRequestException ex) when (ex.StatusCode is null)
{
    Terminal.WriteLine($"Error connecting to Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"[cyan][HINT][/]: Make sure Ollama is running and accessible at [bold]{OllamaBaseUrl}[/].");
    return 1;
}
catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
{
    Terminal.WriteLine($"Could not find Ollama: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"[cyan][HINT][/]: Make sure Ollama is running and accessible at [bold]{OllamaBaseUrl}[/].");
    return 1;
}