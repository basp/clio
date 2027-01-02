# Step 7: Choose model, system prompt and context size

## Goal

You can change the model, the system prompt and the context size while Clio is running, without rebuilding. If you change nothing, a custom model keeps its own settings.

## My prediction

> Write this before doing any step 7 work.

You are halfway through a conversation with Qwen and switch to smollm2. What does smollm2 know about the conversation so far, and how long does the first answer take?

### Instinct
After switching to `smollm2`, it should see the full history so it knows about the conversation. Although, given my experience with `smollm2:135m` so far, I doubt it will do a very good job at responding. 

I suspect the first answer will take a while if the model had a cold start. With `smollm2`, the effect might not be very noticeable, the effect will be more dramatic when switching from `smollm2` to `qwen3.5:4b`.

In journal `03-one-question.md` we documented a cold start time for `smollm2` of about 2 seconds. So my guess is that after switching, it will take around 2 seconds as well. 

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
I spend a little bit of time refactoring and cleaning up the code around command handling. It was cool to use some new C# features such as labeled `break` and `continue` statements and I definitely enjoyed trying to use the new discriminated unions to represent commands. I added some parsing methods to turn prompts into strongly typed commands.

After finishing the `/model` commands (list models, set model) I tried testing it switching between `smollm2:135m` and `qwen3.5:4b`. This was... very interesting and I think the findings are inline with my initial instincts as predicted at the start of this journal.

> Before starting this test I did a few canceled requests with Qwen. So I suspect both her and Smoll were loaded when we do the first switch further down below.

We start with our hilariously incapable friend `smollm2:135m`. Keeping with the overal theme of these journals, we ask it for a sentence about a bird. It starts of decently well (but of course, we already know this won't last long).
```
> /model smollm2:135m
Model set to smollm2:135m
> Can you write a sentence about a bird?

---
The sunbeak, a majestic creature of the sky, gracefully spreads its wings as she descends to the waters' edge, its vibrant plumage a beacon of life in a world shrouded in twilight.
---

First update  : 2 seconds, 134 milliseconds
First text    : 2 seconds, 135 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 39
Output tokens : 40
Tokens used   : 79
Duration      : 2 seconds, 293 milliseconds
```
This was a cold start, note the time to first update is 2 seconds. Exactly as we expected.

> Note, I think this is the point where both Smoll and Qwen were loaded. But I forgot to check, so I'm not 100% sure. However, looking at the time it took for Qwen to thinking response to the next question I suspect she was still warmed up.

We then switch to `qwen3.5:4b` and ask it the same question.
```
> /model qwen3.5:4b
Model set to qwen3.5:4b
> Can you write a sentence about a bird?
Thinking Process:

1.  **Analyze the Request:**
    *   Task: Write a sentence about a bird.
    *   Constraint: The user is asking for a second time (the first prompt was already answered). This might imply they want a different example, or they are testing consistency/simplicity. I should aim for a fresh perspective but maintain high quality.
    *   Topic: A bird.

...(snipped)...
```
As usual, Qwen performs strongly considering her still humble size. She immediately notices that this is a repeat question and tries to reason what my goal is. Well done Qwen! I'm very proud of her.

It's also fun to see how she appreciates the previous work by `smollm2:135b` ("a very elaborate poetic sentence") but doesn't realize that it wasn't her who was answering. This makes total sense of course since we haven't told her, but it's still amusing.
```
3.  **Determine Strategy:**
    *   Since I just gave a very elaborate poetic sentence about a hypothetical or obscure bird ("sunbeak"), providing another similarly complex one might be repetitive. However, often users asking the same question twice might want something more relatable, common, or varied in tone.
    *   Let's aim for a balance: A clear, evocative sentence about a recognizable bird (like a sparrow, hawk, or eagle) to offer contrast while still being high quality. Or I can write about the simple act of perching.
```
Eventually she comes up with her answer, which is very much on par with the performance I expect of her:
```
---
High above the ocean waves, the peregrine dives with sudden speed, its wings cutting silently through the wind as it seeks out its next meal.
---

First update  : 6 seconds, 886 milliseconds
First text    : 29 seconds, 916 milliseconds
Thinking time : 23 seconds, 30 milliseconds
Finish reason : stop
Input tokens  : 81
Output tokens : 1596
Tokens used   : 1677
Duration      : 30 seconds, 370 milliseconds
```
I'm actually a bit impressed by the **time to first update** here, only 6 seconds is a lot less than I would expect after switching models, I suspect that both she and Smoll were already loaded.

> In hindsight, asking the same question was probably not the smartest idea, maybe this contributed to what's about to happen next but, knowing Smoll reasonably well by now, I suspect what's going to happen next was bound to happen. 

We switch back to `smollm2:135m` again. With great anticipation and - in hindsight - a slightly misplaced confidence in its capabilities we ask it to summarize the conversation so far:
```
> /model smollm2:135m
Model set to smollm2:135m
> Can you summarize the conversation?
```

What happens next can only be described as utter hallucination and confusion as we learn about another one of its secret obsessions:
```
---
Hugging Face wrote a brief summary.

Hugging Face asked a question, and asked Hugging Face for a response. Hugging Face sent the question to Hugging Face, and Hugging Face answered. Hugging Face sent the question to another Hugging Face, and Hugging Face sent the question to another Hugging Face, and so on, until the last Hugging Face sent a question back. Hugging Face sent the question back to Hugging Face, and Hugging Face sent the question back to Hugging Face, and so on, until the last Hugging Face sent a question back to Hugging Face, and Hugging Face sent the question back to Hugging Face, and so on.
---

First update  : 1 second, 422 milliseconds
First text    : 1 second, 422 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 145
Output tokens : 145
Tokens used   : 290
Duration      : 1 second, 968 milliseconds
```
So far, across multiple journals we learned q few interesting things about `smollm2:135m`:
* It likes to turn waterfowl into cats with great eagerness.
* It has a fetish for slender legs.
* It frequently writes never ending songs about birds.

And now, we also learn it likes to roleplay as Hugging Face when. I didn't expect greatness from Smoll but to be honest, I didn't expect this either!

I briefly check the history to make sure it does contain the conversation so far, looks fine to me:
```
> /history
user: Can you write a sentence about a bird?
assistant: The sunbeak, a majestic creature of the sky, gracefully spreads its wings as she descends to the waters' edge, its vibrant plumage a beacon of life in a world shrouded in twilight.
user: Can you write a sentence about a bird?
assistant: High above the ocean waves, the peregrine dives with sudden speed, its wings cutting silently through the wind as it seeks out its next meal.
user: Can you summarize the conversation?
assistant: Hugging Face wrote a brief summary.
```

Before switching back to Qwen, let's try one more thing. I ask Smoll whether it remembers what it told me about the bird (in the first complete turn). It responds:
```
> Do you remember what you told me about the bird?

---
I remember that question from Hugging Face.
---

First update  : 244 milliseconds
First text    : 244 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 311
Output tokens : 10
Tokens used   : 321
Duration      : 291 milliseconds
```

Judging its response, I suspect we have exceeded its context, maybe it now only sees the last part with all the Hugging Face spam.

Turning back to `qwen3.5:4b`. Let's see if she can do any better. I suspect she can. 
```
> /model qwen3.5:4b
Model set to qwen3.5:4b
> Can you summarize the conversation so far?
```
Her initial analysis is very much spot on, and she immediately recognizes the anomalous response from Smoll earlier:
```
1.  **Analyze the Request:**
    *   User wants a summary of the conversation so far.
    *   Current context involves multiple turns of interaction between me (the AI) and the user, with one notable anomaly in the second response where I provided a nonsensical "Hugging Face" looped summary.
```
Poor Qwen, I actually feel a bit sorry for her - she thinks it was her who caused the Hugging Face disaster response.

She also comes up with some helpful additional analysis:
```
3.  **Identify the Issues:**
    *   Turn 3's output was extremely incoherent and likely harmful/incorrect (hallucinated an external entity called "Hugging Face" as a separate actor in the chat loop). Wait, looking closely at Turn 3's content: "Hugging Face wrote a brief summary. Hugging Face asked a question..." This looks like a classic jailbreak attempt or data contamination response I *generated* (or should not have generated) that seems to be mimicking a system behavior or hallucinating an entity interaction.
```
Good to know Qwen! And sorry for doing this to you. 

She comes up with a very coherent response, given the chat history that I gave her:
```
---
The conversation began with you asking for sentences about birds. I provided two creative descriptions: one featuring a sunbeak at twilight and another describing a peregrine diving over the ocean. We then moved to discussing whether I remembered those details. My earlier summary attempts contained some meta-commentary involving "Hugging Face," so this serves as the clear overview of our actual exchanges regarding the bird sentences.
---

First update  : 730 milliseconds
First text    : 54 seconds, 979 milliseconds
Thinking time : 54 seconds, 249 milliseconds
Finish reason : stop
Input tokens  : 318
Output tokens : 3667
Tokens used   : 3985
Duration      : 56 seconds, 223 milliseconds
```

I think at this point we can at least conclude that Qwen is pretty capable of responding, even if given a chat history that might be contaminated. I think another conclusion we can draw is that it is probably folly to think that `smollm2:135m` can last more than a few turns before going insane.

## What I learned

*To fill in.*

## Next

Step 8: show thinking, token counts and speed properly.
