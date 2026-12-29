# Step 1: An empty program

## Goal

A program that prints one styled line through the terminal library, saved as the first commit.

It does nothing useful, and that is the point. If something fails here, the cause is the setup and not the model or our own code.

## The new idea: plain text and markup are different things

The terminal library can print text in two ways:

- **Plain:** what you pass is what appears.
- **Markup:** tags in square brackets become styling, so `[bold]` makes text bold instead of being printed.

Markup is handy for text we write ourselves. It is risky for text we did not write. Model answers are full of square brackets, such as `items[0]`, and those could be read as tags.

A guideline for the first stages: **our own labels may use markup, text from a model or a user is printed plain or escaped.**

From step 12, model answers are shown with the `MarkdownControl` from XenoAtom.Terminal.UI.Extensions.Markdown. It reads the text as Markdown and does not treat `[bold]` as a markup tag, so the guideline no longer applies to answers.

What stays useful is a habit for our own labels that contain outside text, such as a file name or an error message. Put the value straight into the markup call, as in `WriteMarkup($"[red]{message}[/]")`, and the library escapes it. Build the string in a variable first, and it does not.

## To do

1. Create a Git repository in this folder, with a `.gitignore` for .NET.
2. Create a solution named `Clio`, and one console project in `src/Clio`, targeting `net11.0`. The top folder keeps its name, `harness`.
3. Turn on nullable reference types, and treat warnings as errors. This is easy now and tedious later.
4. Add one package: XenoAtom.Terminal.UI. It brings XenoAtom.Terminal with it. OllamaSharp waits for step 2.
5. Print one styled line.

## Try to break it

- Print `items[0]` and `[bold]` as plain text, then as markup. What is the difference?
- Put `[bold]` in a variable and insert it into a markup call in the two ways described above: directly, and through a string built first. Only one is safe.
- Send the output to a file instead of the screen. Are there strange colour codes in it?

## Done when

- [x] `dotnet run` prints the styled line
- [x] The build gives no warnings
- [x] You can explain when to use plain text and when to use markup
- [x] The first commit contains the code and this entry

## What happened
We added a single package, `XenoAtom.Terminal.UI` and, as a transative dependency,
the `XenoAtom.Terminal` package as well. We used the `Terminal.WriteMarkupLine` to
send a marked-up line (using the XenoAtom markup syntax) and additionally we compared
it with `Terminal.WriteLine` to see what happens with *unescaped* output (such
as `items[0].Name` for example). 

When using `WriteMarkupLine` with unescaped output,
the square brackets are likely to be interpreted as styling instructions. It's
unlikely that the output will correct and most likely that chunks will be missing.
This is not an issue when using the *raw* `WriteLine` method.

When putting markup content in a variable things get a bit tricky. Something
like:
```csharp
var message = "[bold]";
Terminal.WriteMarkupLine($"[red]{message}[/]");
```
Works as expected, and will properly output `[bold]` in red. However, something 
like this doesn't work as one might expect:
```csharp
var message = "[bold]";
var s = $"[red]{message}[/]";
Terminal.WriteMarkupLine(s);
```
When `s` arrives at the `WriteMarkupLine(string)` overload, it's already a completed string and that particular overload `WriteMarkupLine` doesn't recognize it as a 
variable anymore. This means it will be rendered as a markup tag and thus this 
particular markup will end up as an empty string.

## What I learned
The `XenoAtom.Terminal.UI` package depends on `XenoAtom.Terminal` so it does not
need to be added separately. Only add it explicitly if you solely depend on that
particular package. Never send untrusted (dynamic) or potentially breaking output
into a markup component or output.

Markup is the *styling language* as used by **XenoAtom** (and similar toolkits)
and having spurious square brackets in your output can definitely trip it up.
Use `WriteLine` instead or a proper formatter tool that deals gracefully with
unexpected square-bracketed output.

Be weary of building up dynamic styles because they might not behave like you
expect them to behave. I'm particularly thrown off by this example:
```csharp
var message = "[bold]";
var s = $"[red]{message}[/]";
Terminal.WriteMarkupLine(s);
```

## Next

Step 2: list the installed models, with a clear message when Ollama is not running.
