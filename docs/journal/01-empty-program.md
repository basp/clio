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

- [ ] `dotnet run` prints the styled line
- [ ] The build gives no warnings
- [ ] You can explain when to use plain text and when to use markup
- [ ] The first commit contains the code and this entry

## What happened

*To fill in.*

## What I learned

*To fill in.*

## Next

Step 2: list the installed models, with a clear message when Ollama is not running.
