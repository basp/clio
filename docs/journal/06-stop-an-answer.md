# Step 6: Stop an answer

## Goal

You can stop an answer while it is being written, and carry on with the conversation.

Step 5 showed why: smollm2 started a song about birds, never stopped singing, and the only way out was to kill the process.

## My prediction

> Write this before doing any step 6 work.

You stop an answer halfway and then ask "can you finish that?" What will the model do, and what does that depend on?

### Instinct
> Written down before doing any step 6 work.

When an answer stops halfway we either end up with an exception or an incomplete enumeration. The answer will most likely be incomplete and, we should not add it to our conversation history. I suspect our initial prompt for the failed turn **will** be in the history. So a failed session would look like this:
```
> Give me a chapter about a duck.
Thinking Process:

1.  **Analyze the Request:**
2.  **Check for Incomplete Answer:**
3.  **Handle Incomplete Answer:**
4.  **Continue Conversation:**
(... snipped ...)
```
Then either we get an exception or just halted output, we end up with half an answer. This answer should not be added to the history, it clearly failed so the last proper reference point is the user's last prompt. Let's assume it failed and we ask again:
```
> Give me a chapter about a duck.
...(timed out/cancelled response, snipped)...
> Try again please.
```

What the model should see:
* `> Give me a chapter about a duck.`
* `> Try again please.`

It should **not** se its own failed response.

Considering this I expect the model to act on the history that we provide it. We are in control of this history and any failed, canceled or otherwise erroneous response should not be part of it.

## The new idea: cancelling is a request

Nothing in .NET forces a running operation to stop. Instead, you ask it to:

- A `CancellationTokenSource` is the button. Calling `Cancel()` presses it.
- Its `Token` is passed along to the work, which checks it and stops by itself.

`OneTurnAsync` already accepts a token and passes it on. Until now, it was `CancellationToken.None`, a button nobody can press.

**A button works once.** After it has been pressed it stays pressed, so every turn needs a new one.

## Why Ctrl+C behaves oddly now

The terminal library does not end the program on Ctrl+C. It puts an event in a queue, and somebody has to read that queue.

- **While you type,** `ReadLineAsync` reads the queue, sees Ctrl+C and throws `OperationCanceledException`.
- **While the model answers,** nobody reads the queue. The event waits until the next `ReadLineAsync`, which is then canceled straight away.

So during an answer, two things have to happen at the same time: reading the answer, and watching the queue.

## To do

1. Create a new `CancellationTokenSource` for every turn, and pass its token to `OneTurnAsync`.
2. During a turn, also read `Terminal.ReadEventsAsync`. Cancel the turn when a `TerminalSignalEvent` arrives.
3. Stop watching as soon as the turn ends, and wait until it has really stopped. Otherwise, the watcher and the next `ReadLineAsync` both read the queue, and your typing gets lost between them.
4. Decide what to keep of a stopped answer. See below.
5. Show clearly that an answer was stopped.
6. Give Ctrl+C its own behavior at the prompt. The message about the Ollama client is not true there.
7. Update the status in the README.

## A trap: a stopped answer may look like a finished one

OllamaSharp does not always throw when you cancel:

| When you cancel | What happens |
|---|---|
| Before the answer starts | `OperationCanceledException` |
| While the answer is streaming | The stream simply ends, without an exception |

In the second case `OneTurnAsync` returns normally with half an answer. Check the token after the loop to tell the difference. The finish reason and token counts are missing too, because they come with the last update.

## Questions to answer while building

What should the model remember of a stopped answer?

- **Keep the visible text.** "Can you finish that?" works, but the model may not know it was interrupted.
- **Remove it.** The conversation stays clean, but the model has not seen what you have read.

Also decide what happens when only thinking had arrived. An assistant message without any text should not go into the list.

## Try to break it

- Ask smollm2 for a small song about a bird, and stop it.
- Stop before the first update, for example during a cold start.
- Stop while Qwen is thinking, then look at `/history`.
- Stop an answer and ask "can you finish that?"
- Press Ctrl+C twice quickly. Is the next prompt still normal?
- Type something while the model is answering. Where does it go?
- After stopping, is the GPU really idle? Use `nvidia-smi`.

## Done when

- [x] Ctrl+C stops an answer, and the next prompt works normally
- [x] Stopping works before the first update, during thinking and during the answer
- [x] It is clear on the screen that the answer was stopped
- [x] You have decided what stays in the history, and written down why
- [x] Ctrl+C at the prompt does something sensible
- [x] The build gives no warnings
- [x] The code and this entry are committed

## What happened

With `xianna` running in Ollama, a virtual terminal sent Ctrl+C before the first update, during thinking and during the answer. Each time Clio printed `Answer stopped.` and returned to the prompt. `/history` showed all three questions and no answers. The next turn finished normally.

The question stays because it was already asked. The unfinished answer stays on screen only, so the model can try again without treating a fragment as a complete reply. If you ask "can you finish that?", the model has no way to know where it stopped.

Ctrl+C while typing discards the line. Anything typed while the model answers is ignored.

## What I learned

One cancellation source per turn is enough. Ctrl+C stops the answer. When the answer finishes on its own, the same source stops the input watcher. Waiting for the watcher in `finally` gives the next prompt sole access to the keyboard.

Checking the token after the stream ends lets both ways of stopping skip the history update and the metrics.

## Next

Step 7: choose the model, system prompt and context size.
