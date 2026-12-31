# Step 5: A conversation

## Goal

You type a message, the model answers, and you can keep going. The model remembers what was said before.

## My prediction

> Write this before doing any step 5 work.

After ten questions and answers, does the time until the first update grow, shrink or stay the same? Why?

*To fill in.*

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

## Try to break it

- Tell the model your name, ask something else, then ask what your name is.
- Skip part 4 on purpose and do the same. What changes?
- Quit Ollama in the middle of an answer, start it again, and ask something else. Does the conversation continue properly?
- Press Ctrl+C while typing, and while the model is answering.
- Keep talking to a thinking model and watch the input tokens. `AddMessages` also adds the thinking to the list, and OllamaSharp sends it back. How much of the 8k context does that use?

You do not have to solve the last two here. Stopping an answer is step 6, and leaving out old thinking is step 8.

## Done when

- [ ] The model remembers something from two turns ago
- [ ] A failed answer does not end the program, and the conversation still works afterwards
- [ ] Input and output tokens are shown for every turn
- [ ] You can explain where the memory is
- [ ] The build gives no warnings
- [ ] The code and this entry are committed

## What happened

*To fill in.*

## What I learned

*To fill in.*

## Next

Step 6: stop an answer without leaving the program.
