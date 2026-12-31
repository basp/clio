# Step 5: A conversation

## Goal

You type a message, the model answers, and you can keep going. The model remembers what was said before.

## My prediction
After ten questions and answers, does the time until the first update grow, shrink or stay the same? Why?

### Instinct
> Written before doing any step 5 work.

I think for a non-thinking model like `smollm2:135m` the time until first update might increase a little bit but not by much. Not in a way that would affect the overal user experience. I suspect it will find a first vector soon enough and then just start blindly following a path until it hits some kind of internal or external limit.

For a thinking model like `qwen3.5:4b`, I suspect that the time **will** increase in a significant way. My instinct is that a more complex prompt will lead to longer internal debates (thinking time). If this is the case, it should affect the time until the first actual response chunk arrives.

### Findings
> Written during or after doing some step 5 work.

For a thinking model like `qwen3.5:4b` the **time to first update** stays pretty consistent around 500 ms throughout the conversation. But this is just the start of the thinking phase. The **time to first text** tends to increase as the stories get more complex. I don't think this is necessarily the cause of a *longer* prompt. I think a very long prompt that boils down to a simple ask will still invoke a swift response. Conversely, a short but complicated prompt can cause a very long thinking phase.

However, during a longer chat session, the model has to keep track of what is what, who is who and the topic and subjects of the conversation. In this circumstance, especially when the user is not always perfectly clear, the model might lose track of one or more of these context variables. And in general, it has to reason a lot more to keep track of them. Don't be surprised to see **lots** of `*Wait, ...*` messages in the thinking output when the model is self-correcting.

The chat history gets longer and the model often has to reason more deliberately in order track the events and who is who of the fictional stories. For a relatively small model like `qwen3.5:4b`, it does a reasonably good job of playing along as a fictional character. And it can handle surprisingly long conversations (at least it does a lot better job than I expected). Even after a relatively long session, **time to first text** is still under 30 seconds, which I find acceptable given my hardware.

## The new idea: the model remembers nothing

A model has no memory between requests. When it seems to remember, that is because the program sent the whole conversation again, with the new question at the end.

So the memory is ours: a list of messages. Each `ChatMessage` has a role that says who is speaking:

| Role | Who |
|---|---|
| `System` | Instructions from the program. Not used yet, see decision 7 |
| `User` | You |
| `Assistant` | The model |

Each turn has the same four parts:

1. Read a line, and add it to the list as a `User` message.
2. Send the **whole** list.
3. Show the answer while it streams in, as in step 4.
4. Add the answer to the list as an `Assistant` message.

If you forget part 4, the model sees your questions but not its own answers.

This list is what makes Clio more than a way to ask questions. Everything a harness does later, such as running tools, trimming and saving, is work on this list.

## To do

1. Create an empty `List<ChatMessage>` before the loop.
2. Read a line with `Terminal.ReadLineAsync`. Set `Echo = true` in its options, so that you see what you type.
3. Decide how to leave the program, for example with an empty line or `/exit`.
4. Send the list instead of a single text.
5. After the answer, add it to the list with `AddMessages`, which accepts your list of updates.
6. Start the times and the "first" flags again for every turn.
7. Show the input and output token counts separately, instead of only the total.
8. Move the error handling inside the loop, so that one failed answer does not end the conversation.
9. Update the status in the README.

## Questions to answer while building

- An answer fails halfway. Your question is already in the list, but there is no answer. What should happen to it?
- What happens to the input token count with every turn? Decision 8 is about what that costs.

### Answers
* If an answer fails and the question is already in the list the question should remain there - it has already been asked. To continue we should ask the model to "try again" or something similar; not pose the same question again.
* Generally, a turn will have more output tokens than input when asking for text. If you're asking the model to analyze an image, or to summarize or categorize something, it's probably the other way around.
* This means that the prompt **will** grow. How much it will grow depends on what you're doing though. Under normal circumstances, assuming similarly sized turns, it grows linearly. The cumulative amount of input submitted grows quadratically. Prompt caching can substantially reduce how much of that input needs to be processed again.
* 
## Try to break it

- Tell the model your name, ask something else, then ask what your name is.
- Skip part 4 on purpose and do the same. What changes?
- Quit Ollama in the middle of an answer, start it again, and ask something else. Does the conversation continue properly?
- Press Ctrl+C while typing, and while the model is answering.
- Keep talking to a thinking model and watch the input tokens. `AddMessages` also adds the thinking to the list, and OllamaSharp sends it back. How much of the 8k context does that use?

You do not have to solve the last two here. Stopping an answer is step 6, and leaving out old thinking is step 8.

#### Trying
* Model seems to remember history. It can tell names and sometimes even multiple persons apart (when it's in a good mood) over a long period of time.
* `Ctrl-C` is kind of odd right now, it doesn't really quit the application (I have to `Ctrl-Break` instead) and I suspect a handler is capturing the keypress. 
* Quitting Ollama invokes `HandleIOError` which tells the user the answer is most likely incomplete. It keeps the REPL going.
* All expected runtime errors keep the REPL going.
* We can't use `Ctrl-C` anymore to quit the application. It will just cancel the current prompt and start a new one. To exit, use `Ctrl-Break` instead. Or prompt `/exit` or `/quit` to exit cleanly.
* I wasn't able to force the model into a failed answer. However, the prompt loop seems to be quite resilient as I have to `Ctrl-Break` to force quit the process.

## Done when

- [x] The model remembers something from two turns ago
- [x] A failed answer does not end the program, and the conversation still works afterward
- [x] Input and output tokens are shown for every turn
- [x] You can explain where the memory is
- [x] The build gives no warnings
- [x] The code and this entry are committed

## What happened
At one point, during a longer conversation, **Qwen**'s internal reasoning seemed to lose track of the conversation, and it started wondering about what the last prompt was. This made me question the integrity of the history (the `ChatMessage` list) that I was passing along. So I added a `WriteHistory` method that prints the history **before** sending the request to the chat client. The `WriteHistory` method seems to show that the history is intact and in the expected order. So I suspect this lost state might be us pushing beyond the context window.


## What I learned

*To fill in.*

## Next

Step 6: stop an answer without leaving the program.
