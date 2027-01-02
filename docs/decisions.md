# Decisions

These are starting positions, not rules. When one changes, keep the old text and add what changed and why.

## 1. Target .NET 11

*2026-12-29, decided*

The project targets `net11.0`. Prototyping with it has gone well, and the installed SDK is already 11.0.101. XenoAtom.Terminal.UI is built for `net10.0`, which a .NET 11 project can use.

It also gives us C# 15, including union types: a value that is exactly one of a fixed set of types, checked by the compiler. That may suit step 9, where the conversation has to report "some text", "some thinking", "a tool call" or "finished".

**Reconsider when:** a library misbehaves on .NET 11. Going back means changing the target framework and replacing any C# 15 features used.

### Earlier version: target .NET 10

*2026-12-29, rejected, replaced the same day*

XenoAtom.Terminal.UI targets `net10.0`. .NET 11 is also out, but both versions are supported until 14 November 2028, so moving to 11 would not buy extra support time.

## 2. Use `IChatClient` for chat, and OllamaSharp only for Ollama matters

*2026-12-29, decided*

OllamaSharp offers two ways to chat: its own `Chat` class, and the `IChatClient` interface from Microsoft.Extensions.AI. `Chat` is quicker to start with, but it keeps the history and runs the tools for you, and those are the parts a harness exists to control.

So conversation code sees only `IChatClient`. OllamaSharp appears where the client is created, where models are listed, and where Ollama-specific options such as the context size are set. For the same reason, tools use the Microsoft.Extensions.AI types and not OllamaSharp's `[OllamaTool]` attribute.

This also makes testing easier, because a fake `IChatClient` is small.

**Reconsider when:** something important in Ollama cannot be reached this way.

## 3. Write the tool loop by hand first

*2026-12-29, decided*

Microsoft.Extensions.AI can run tools automatically. The loop is the heart of a harness, so step 13 writes it by hand. After step 16, compare it with the built-in version and choose.

**Reconsider when:** the comparison shows the built-in version does everything needed.

## 4. Start inline, move to full screen at step 10

*2026-12-29, to be decided*

Reconsider full screen at step 10. We might not need it.

Steps 1 to 8 print to the normal terminal, which keeps attention on the model. Step 10 moves to a full-screen layout, because the library's scrolling conversation view and prompt editor suit it well.

The cost is that a full-screen app does not leave the conversation in the terminal's own scrollback, and selecting text with the mouse can work differently.

**Reconsider when:** you reach step 10. By then you will know whether you miss the scrollback.

## 5. Add structure only when a step needs it

*2026-12-29, decided*

One project, no dependency injection container and no configuration framework at the start. The second project arrives at step 9, because tests need it.

**Reconsider when:** the same wiring has been written by hand for the third time.

## 6. Three models, each with a job

*2026-12-29, decided*

| Model | Job |
|---|---|
| A smollm2 variant | Quick checks in steps 1 to 6: does text arrive, does stopping work |
| qwen3.5:4b, or a custom model based on it | The everyday model from step 7 |
| gemma4:e4b, or a custom model based on it | The second opinion: every tool step must also work here |

All three are listed as supporting tools, but smollm2 is small and has only an 8K context. When it handles a tool badly, that says little about the harness.

Testing on two model families shows whether a problem is in our code or in one model.

On the desktop, qwen3.5:4b runs at about 90 tokens per second. gemma4:e4b runs there partly on the processor, so it is slower. If that gets in the way, use gemma4:e2b-it-qat on the desktop and keep e4b for the laptop.

**Reconsider when:** tool use at step 13 shows that one of them is clearly better.

## 7. Respect the Modelfile

*2026-12-29, to be decided*

NOTE: We might want to model agents more dynamically, for example with a database of instructions. We should consider this when the time comes.

Many of the installed models are custom, with their own settings. Ollama applies a Modelfile's settings first, and anything sent with a request replaces them. A system message in the conversation likewise replaces the Modelfile's `SYSTEM` text.

So the harness sends a context size or system prompt only when you set one yourself. Otherwise it would silently cancel the customisation.

**Reconsider when:** the harness needs its own system prompt to explain its tools, probably at step 14. Then the two texts have to be combined on purpose.

## 8. Keep the start of a conversation unchanged

*2026-12-29, proposed*

On the laptop, reading a long prompt is slow. In [measurements on the same processor and GPU](https://github.com/gonicolas12/My_AI/pull/71), a prompt of 12,100 tokens was read at 332 tokens per second with a 16-bit context, and 150 with an 8-bit context. That is roughly 35 or 80 seconds before the first word appears. See the experiment in the step 0 journal entry. The desktop should be faster, but has not been measured yet.

Ollama can skip the part of a prompt it has already read, but only while the beginning stays the same. So:

- The system prompt and the list of tools stay fixed during a conversation. The current time, for example, does not go into the system prompt.
- New messages are added at the end.
- Tools return limited amounts of text (step 14).
- Trimming history (step 17) happens rarely and in large pieces, because each trim means reading everything again.

Removing old thinking (step 8) also changes earlier text. Measure what that costs before choosing how to do it.

**Reconsider when:** the numbers shown from step 8 onwards tell a different story.

## 9. The history only hold complete turns

*2026-01-02, decided*

A question and its answer are added together, and only when the answer is complete. If a turn is stopped or fails, neither is kept. Loose questions confused the model, and a partial answer can keep causing wrong answers, as Joey the duck found out.

The cost is that "try again" and "finish that" do not work. Press up to ask again.

**Reconsider when:** tools can change files (step 15). A stopped turn may then have changed something the model should know about.