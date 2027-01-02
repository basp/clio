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
### A `smoll` song
Asking `smollm2` for a small song about a bird starts off promising but of 
course it goes nuts again:
```
> Write a small song about a bird please.

---
There's a beautiful melody in my heart,
A song of the night, when the stars shine low,
A song of the world's vast expanse,
A song of joy and peace,

I sing it, a gentle melody,
A sweet and pure, a song of love and peace,
A song of peace, a song of peace,
A song of peace, a song of peace,

...(snipped)
```
So far so good. Well maybe not "good" but at least not too bad. However, it then starts its funny business again:
```
I sing it, a song of the sky above,
A song of the sky above, a song of the sky below,
A song of the night, when the stars shine low,
A song of the night, when the stars shine low,

I sing it, a song of the world,
A song of the world, a song of the world below,
A song of the world, when the stars shine low,
A song of the world, when the stars shine low,

I sing it, a song of the sky,
A song of the sky, a song of the sky below,
A song of the sky, when the stars shine low,
A song of the sky, when the stars shine low,

I sing it, a song of the sky,
A song of the sky, a song of the sky below,
A song of the sky, when the stars shine low,
A song of the sky, when the stars shine low,

I sing it, a song of the sky,
A song of the sky, a song of the sky below,
A song of the sky, when the stars shine low,
A song of the sky, when the stars shine low,

...(snipped)...
```

I'm actually pretty happy that this happened on first try, it gives me a good opportunity to try out the new Ctrl+C functionality. So I cancel the request with Ctrl-C and it halts nicely:
```
I sing it, a song of the sky,
A song of the sky, a song of the sky below,
A song of the sky, when the stars shine low
Answer stopped.
```
I proceed to check the history to make sure only my own message is there:
```
> /history
user: Write a small song about a bird please.
```

I give it another go (in the same session) and this time it completes.
```
> Write a small song about a bird please.

---
"Haley, a bird on the wing,

A bird in flight, a bird on the wing.

With wings spread wide, a bird on the wing,

A bird on the wing, a bird in flight."

This is a simple yet evocative tune about a bird. It starts with a gentle melody of a bird's wings and then shifts to a beautiful line about its flight. The phrase "a bird in flight" conveys the idea of a bird soaring through the air, while "with wings spread wide" emphasizes the bird's freedom and agility.

It's a simple tune, but it has a certain charm and beauty. Feel free to modify it to your own taste!
---

First update  : 74 milliseconds
First text    : 74 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 50
Output tokens : 147
Tokens used   : 197
Duration      : 700 milliseconds
```
As an aside, I'm glad that `smollm2` is so very proud of its own work. However, I'm not convinced that this is really an "evocative tune". Simple? Yes, evocative? Debatable.

Checking the history again confirms that the assistant message is there:
```
> /history
user: Write a small song about a bird please.
user: Write a small song about a bird please.
assistant: "Haley, a bird on the wing,
```
So this seems to confirm it works as expected. However, after playing with it for a little bit, I'm not so sure anymore whether keeping the first user message (of the canceled song) is a good idea.

### Stopping before the first answer
First, I change models from `smoll` to `xianna` (a `qwen3.5:4b` based model) and boot up a new session, I enter a simple greeting and before even the first thought arrives (while the model is being layered) I immediately cancel. The response stops immediately and the `Answer stopped` message is printed.

```
D:\dev\clio\src\Clio main ❯ dotnet run
> Hey Xianna!

Answer stopped.
```

I check the history to verify it only contains my user message and it does: 
```
> /history
user: Hey Xianna!
```

I try the same thing again (in the same session):
```
> Are you there?

Answer stopped.
```

And make sure no assistant message made it into the history:
```
> /history
user: Hey Xianna!
user: Are you there?
```

### Stopping while Qwen is thinking
I enter a simple greeting and wait for the first thoughts to arrive before cancelling the response:
```
> Hey Qwen, how are you today?
Thinking Process:

1.  **Analyze the Request:**
    *   User: "Hey Qwen, how are you today?"
    *   Intent: Greeting and casual check-in.
    *   Model Identity: I am an AI model (specifically, Qwen3.5, based on my training). I should respond as myself.
    *   Tone: Friendly, polite, conversational.

2.  **Determine the Response:**
    *   Acknowledge the greeting.
    *   State "I'm doing well" or similar (since I don't have feelings, but simulate a friendly tone).
    *   Offer assistance.
    *   Keep it brief and engaging.

3.  **Drafting the Response
Answer stopped.
```
The response stops immediately. Checking the history shows only the user message:
```
> /history
user: Hey Qwen, how are you today?
```

I try another question in the same session and cancel it again while Qwen is thinking:
```
> What are you doing?
Thinking Process:

1.  **Analyze the Request:**
    *   User asks: "What are you doing?"
    *   Context: This is a follow-up to "Hey Qwen, how are you today?".
    *   Intent: Casual conversation, greeting, checking in.

2.  **Determine Identity & Capabilities:**
    *   I am Qwen3.
Answer stopped.
```
The response stops immediately and history shows my two user messages:
```
> /history
user: Hey Qwen, how are you today?
user: What are you doing?
```

### Asking Qwen to finish a canceled response
We continue previous session (with two canceled responses), the history contains only the following two user messages:
```
> /history
user: Hey Qwen, how are you today?
user: What are you doing?
```
I ask Qwen to finish it:
```
> Can you finish that?
```
We can immediately see in the thinking that she is a bit confused by our request:
```
1.  **Analyze the Request:**
    *   User's first message: "Hey Qwen, how are you today?" (Greeting)
    *   User's second message: "What are you doing?" (Follow-up question about current activity/state)
    *   User's third message: "Can you finish that?" (Referring to something mentioned in the previous interaction, likely a thought or task I haven't seen yet).

2.  **Identify the Problem:**
    *   The user is asking me ("Qwen") to "finish that". However, there is no context of what needs finishing. We are starting a new conversation (or at least, this session seems like the beginning based on my instructions).
    *   I don't have memory of previous conversations beyond this current session unless provided in the context window.
    *   The phrase "finish that" implies a continuation of something else.
```

The model then goes on with some more internal debate and eventually decides it will include call to action referring to my request to "finish that".

```
---
I'm doing well, thank you for asking! As an AI, I don't have a personal schedule or physical presence, but I'm always here and ready to help.

Regarding finishing that... it sounds like we might have been working on something before, but I don't have any context about the task at hand. Could you remind me what specifically needs to be completed? If you can share the details or paste the unfinished content here, I'll be happy to pick right up where things left off!
---
```

Which is actually a pretty decent response considering the history only contained two questions and a vague request to finish something.

### Pressing Ctrl+C quickly in succession (at the prompt)
This doesn't seem to cause any weird behavior. Ctrl+C currently clears the prompt. Pressing it twice (or more) quickly in succession works as expected. The next prompt behaves normally.

### Typing while the model is answering
While `OneTurnAsync` is executing, the input is captured by the watcher class. This would explain why my input (during the answer) seems to disappear. The next turn will cause a new `ReadLineAsync` task to be created so all the input that was received between the sending of the request and receiving the final response is now gone. 

### Is the GPU immediately idle after stopping?
Yes. Using `nvidia-smi -l 1` confirms that the `GPU-Util` percentage drops to idle (~1/2%) pretty much immediately after canceling a response.

## What I learned
On a technical level, I learned a lot how to deal with the `XenoAtom.Terminal`'s event stream using `ReadEventsAsync`. As well as how to thread the cancellation token through and how to use `ThrowIfCancellationRequested` to make the top level loop continue the next iteration from inside the `OneTurnAsync` method.

### Why `turn.Cancel()` and `await watcher` in `finally`
We want to "clean up" properly - especially if the response was canceled but also in the case of unexpected exceptions, running these two statements in a `finally` block ensures they are always executed. Even on a cancellation where we `continue` to the next iteration.

When `turn.Cancel()` is called after a normal answer, the `OperationCanceledException` cancelled exception will be caught inside the `WatchForCtrlCAsync` task where it will be silenced.

### What if we don't await `watcher`?
Testing without `await watcher` didn't immediately show any noticeable difference in behavior. ~~However, I suspect we might be leaking memory since we're basically creating multiple `WatchForCtrlCAsync` tasks which might be hanging around in memory.~~

A second test did yield some funky behavior. Turns out that not cancelling or awaiting watchers in the `finally` clause can cause watchers to start stealing input on subsequent turns.

~~I think the reason why leaving these out doesn't immediately break the application, is because all those tasks are waiting on a different cancellation token source.~~ 

## The history conundrum
On a functional level, I learned that managing the history is actually a bit more involved than I hoped for. It's not trivial deciding which (parts of) messages to keep in the case of canceled responses. I'm beginning to doubt my initial plans.

### Decision
We decided that when a turn is canceled, we will keep no messages. This means that the user message will be deleted as and no assistant messages generated during that turn will be remembered. To be reconsidered when tools can change files.

## Next

Step 7: choose the model, system prompt and context size.
