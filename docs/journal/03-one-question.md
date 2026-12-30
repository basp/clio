# Step 3: One question, one answer

## Goal

Clio sends one fixed question to a model and prints the answer.

There is no input, no streaming and no history yet. Those are steps 4 and 5.

## The new idea: talk to an interface, not to Ollama

`IChatClient` comes from Microsoft.Extensions.AI. It describes what any chat model can do: take messages, give a response. `OllamaApiClient` is one implementation of it.

Decision 2 says that conversation code sees only `IChatClient`. This step is where that starts:

- **One line** creates the `OllamaApiClient` and names the model. That line knows about Ollama.
- **Everything after it** uses a variable of type `IChatClient`, and does not know what is behind it.

The benefit comes at step 9, when a fake model takes Ollama's place in the tests.

**What comes back** is a `ChatResponse`, not a string. It holds the messages, but also which model answered, why it stopped and how many tokens it used. `Text` gives only the answer. A model that thinks first has its thinking stored separately, so it is not part of `Text`.

## To do

1. Choose a small model for this step, such as the smollm2 variant (decision 6).
2. Replace the model list in `Program.cs`. It stays in Git, and returns in step 7.
3. Create the client with the address and the model name, in a variable of type `IChatClient`.
4. Ask a fixed question with `GetResponseAsync`, and wait for the whole answer.
5. Print the answer. It comes from a model, so print it as plain text (step 1).
6. Print the finish reason and the token counts below it.
7. Update the status line in the README.

## Questions to answer while building

- What does the variable of type `IChatClient` no longer let you do that `OllamaApiClient` did? Is that a loss?
- Which line would change if Clio had to use a different provider?

## Try to break it

- Misspell the model name. Ollama answers with a 404, which ends up in the second `catch` from step 2. Is its message still true?
- Ask the same question twice. Is the answer the same? Is the second one faster, and why?
- Ask one of the thinking models the same question. How long do you look at an empty screen?
- Ask for a very long answer from a slow model. `HttpClient` gives up after 100 seconds by default, and without streaming the whole answer has to arrive within that time. Which exception do you get, and do we catch it?

You do not have to solve the last two here. Step 4 improves both. Write down what you see, so that you can compare.

## Done when

- [ ] A fixed question gets an answer
- [ ] Only one line mentions `OllamaApiClient`
- [ ] A misspelled model name gives a message that is true
- [ ] You can explain what `IChatClient` gives us
- [ ] The build gives no warnings
- [ ] The code and this entry are committed

## What happened

*To fill in.*

## What I learned

*To fill in.*

## Next

Step 4: show the answer while it is being generated.
