using System.Diagnostics;
using Humanizer;
using OllamaSharp;
using XenoAtom.Terminal;

const string OllamaBaseUrl = "http://localhost:11434";
// const string OllamaBaseUrl = "http://www.example.com/";

using var ollama = new OllamaApiClient(OllamaBaseUrl);

try
{
    var models = await ollama.ListLocalModelsAsync();
    foreach (var m in models.OrderByDescending(x => x.ModifiedAt))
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
        $"Make sure Ollama is running and accessible at [bold]{OllamaBaseUrl}[/].");
    return 1;
}
catch (HttpRequestException ex)
{
    Terminal.WriteLine($"Unexpected answer: {ex.Message}");
    Terminal.WriteMarkupLine(
        $"""
         Something answered at this address, but it returned an error.
         Is [bold]{OllamaBaseUrl}[/] the address of Ollama?
         """);
    return 1;
}