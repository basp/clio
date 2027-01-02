# Step 7: Choose model, system prompt and context size

## Goal

You can change the model, the system prompt and the context size while Clio is running, without rebuilding. If you change nothing, a custom model keeps its own settings.

## My prediction

> Write this before doing any step 7 work.

You are halfway through a conversation with Qwen and switch to smollm2. What does smollm2 know about the conversation so far, and how long does the first answer take?

*To fill in.*

## The new idea: "not set" is a value too

Each setting can come from several places. The last one that says something wins:

1. Ollama's default, such as `OLLAMA_CONTEXT_LENGTH`
2. The Modelfile
3. The request from Clio

Clio is last, so it always wins. That is why it has to be able to say nothing (decision 7). In C#, that is what `int?` and `string?` are for: `null` means "I have no opinion, use what is there". A default of 8192 would be an opinion, and would silently replace the value in a Modelfile.

## To do

Build it in three parts, and commit after each one.

**Part 1: the model**

1. Replace the `model` constant by a value that can change. The error messages use it too.
2. Add a `/model` command that lists the installed models and lets you pick one. `SelectionPrompt` from `XenoAtom.Terminal.UI.Prompts` does the picking. Esc throws `OperationCanceledException`, and should leave everything as it was.

Listing models is an Ollama matter, so it needs an `OllamaApiClient` and not an `IChatClient` (decision 2). Keep the two apart.

**Part 2: the context size**

3. Add a `/context` command, for example `/context 16384`. Set it with `AddOllamaOption(OllamaOption.NumCtx, ...)` on the `ChatOptions`.
4. Without a number, show the current value, or say that Ollama and the model decide.

**Part 3: the system prompt**

5. Add a `/system` command. Put the text in `ChatOptions.Instructions`. OllamaSharp sends it as a system message, and it stays out of your message list.
6. Make it possible to go back to "not set", for both the context size and the system prompt.
7. Update the status in the README.

Settings last as long as the program runs. Saving them comes later, if you miss it.

## Questions to answer while building

- Should the conversation continue when you change the model, or start again?
- There are now at least six commands. When does the row of `if` statements become a problem, and is it one already? (decision 5)
- What should happen with `/contxt 16384`? Should the model see that?

## Try to break it

- Use a custom model with its own `SYSTEM` text. Change nothing, and check that it still behaves as itself. Then set a system prompt. What is left of its character?
- Raise the context size until the model no longer fits in 6 GB. Watch `nvidia-smi` and the processor, and measure how much slower the answers get.
- Set a context size of 512 and have a conversation. When does the model start to forget? Watch the input tokens.
- Enter `/context banana`, `/context -5` and `/context 0`.
- Change the context size in the middle of a conversation. Why is the next answer slow to start?

## Done when

- [ ] You can change all three without rebuilding
- [ ] You can set the context size and system prompt back to "not set"
- [ ] A custom model keeps its own settings if you change nothing
- [ ] Wrong input gives a clear message and changes nothing
- [ ] You have chosen a context size for the desktop, based on measurements
- [ ] The build gives no warnings
- [ ] The code and this entry are committed

## What happened

*To fill in.*

## What I learned

*To fill in.*

## Next

Step 8: show thinking, token counts and speed properly.
