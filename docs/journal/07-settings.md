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

> Updated after building it. The first version used `SelectionPrompt` to pick a model. That prompt opens a dropdown, and dropdowns only work in full screen. Typed commands turned out simpler, and all three settings now work the same way.

Build it in parts, and commit after each one.

**The commands**

1. Turn a line that starts with `/` into a typed command. A `Command` is a union of all possible commands, so each one carries exactly the data it needs.
2. Make sure a command never reaches the model, not even a misspelled one.

**Part 1: the model**

3. `/model` lists the installed models. `/model <name>` switches, if that model exists.
4. Show the current model in the error messages, and not the one Clio started with.

Listing models is an Ollama matter, so it needs an `IOllamaApiClient` and not an `IChatClient` (decision 2). One `OllamaApiClient` is both, and `LoopAsync` receives it as two separate parameters.

**Part 2: the context size**

5. `/context <number>` sets the size, with `AddOllamaOption(OllamaOption.NumCtx, ...)` on the `ChatOptions`.
6. `/context` shows the current value and where it comes from: the request, the Modelfile or the environment variable. If none of them says anything, Ollama decides.

**Part 3: the system prompt**

7. `/system <text>` sets the system prompt, in `ChatOptions.Instructions`. OllamaSharp sends it as a system message, and it stays out of your message list.
8. `/system` shows the current prompt and where it comes from.

**Going back to "not set"**

9. `/context default` and `/system default` clear the setting, so that the Modelfile counts again. Anything else that is not valid gives a message and changes nothing.

**Finally**

10. Update the status in the README.

An extra that came out of building this: `/show-parameters` shows the parameters in the Modelfile.

Settings last as long as the program runs. Saving them comes later, if you miss it.

## Questions to answer while building

- Should the conversation continue when you change the model, or start again?
- The row of `if` statements became a parser with typed commands. Was that worth it at this size? (decision 5)
- What should happen with `/contxt 16384`? Should the model see that?

## Try to break it

- Use a custom model with its own `SYSTEM` text. Change nothing, and check that it still behaves as itself. Then set a system prompt. What is left of its character?
- Raise the context size until the model no longer fits in 6 GB. Watch `nvidia-smi` and the processor, and measure how much slower the answers get.
- Set a context size of 512 and have a conversation. When does the model start to forget? Watch the input tokens.
- Enter `/context banana`, `/context -5` and `/context 0`.
- Change the context size in the middle of a conversation. Why is the next answer slow to start?

## Done when

- [x] You can change all three without rebuilding
- [x] You can set the context size and system prompt back to "not set"
- [x] A custom model keeps its own settings if you change nothing
- [ ] Wrong input gives a clear message and changes nothing
- [ ] You have chosen a context size for the desktop, based on measurements
- [x] The build gives no warnings
- [ ] The code and this entry are committed

## What happened
I spend a little bit of time refactoring and cleaning up the code around command handling. It was cool to use some new C# features such as labeled `break` and `continue` statements and I definitely enjoyed trying to use the new discriminated unions to represent commands. I added some parsing methods to turn prompts into strongly typed commands.

### Building and testing `model` commands
After finishing the `/model` commands (list models, set model) I tried testing it switching between `smollm2:135m` and `qwen3.5:4b`. This was... very interesting and I think the findings are inline with my initial instincts as predicted at the start of this journal.

> Before starting this test I did a few canceled requests with Qwen. So I suspect both her and Smoll were loaded when we do the first switch further down below.

We start with our hilariously incapable friend `smollm2:135m`. Keeping with the theme of these journals, we ask it for a sentence about a bird. It starts of decently well (but of course, we already know this won't last long).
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

### Building and testing `context` commands
While setting the context size per request is easy enough, obtaining the real value which is used at runtime turns out to be more complicated than I hoped for. `Microsoft.Entensions.AI` has no dedicated API. We have to resort to using `ChatOptions.AdditionalProperties`. To be honest, the `OllamaSharp` interface is arguably worse.

I'm currently trying to get the value that is baked into the model file. My first instinct was to go for the `ShowModelAsync` API since I remember seeing that value in there when using `ollama show <modelname>`. If I thought using `AdditionalProperties` was not too ergonomic, this gave me a somewhat rude awakening. Using the `IOllamaApiInterface`:
```
var info = await ollama.ShowModelAsync("qwen3.5:4b");
var modelfileParams = info.Parameters;
```
This doesn't sound unreasonable, but then we find out that the `Parameters` property is a `string?` of all things. Of course its nullable too. Great. I suddenly find myself longing for `AdditionalProperties`.

Anyway, plowing on. I have no clue how this string is formatted. My instinct tells me it's probably based on whitespace or (if lucky) some kind of actual separators. I'm too lazy to investigate this on the web, so I just implement a new command `/show-parameters` which shows me exactly what this string contains.

Finally, the great reveal:
```
> /show-parameters
presence_penalty               1.5
temperature                    1
top_k                          20
top_p                          0.95
```
I must admit, the output is a bit unexpected and I'm impressed by how well formatted it is. I see all the usual suspects in there, nothing out of the ordinary. The `num_ctx` value is missing but that is to be expected: that parameter wasn't explicitly specified for this model's modelfile.

I quickly edit my custom `clio` modelfile with an obviously small value:
```
PARAMETER num_ctx 2048
```

After baking the modelfile I try again:
```
> /show-parameters
presence_penalty               1.5
temperature                    1
top_k                          20
top_p                          0.95
```
For a moment I'm thrown aback. I was expecting to see `num_ctx` in there. Then I realize I'm not talking to the right model. I switch and try again:
```
> /model clio:latest
Model set to clio:latest.
> /show-parameters
draft_num_predict              3
num_ctx                        2048
temperature                    0.8
top_k                          64
top_p                          0.9
```
There it is! It's certainly not ideal to work with a string but this gives me hope. I figure a simple Regex might do the trick. However, I am ashamed to report I was a bit lazy here. I took the output from the console (the parameter string) and asked Gemini for the easiest way to extract the `num_ctx` value. It comes up with a decent suggestion, it's basically a one line and I used it in the `HandleShowContextCommand` method.
```
var match = Regex.Match(
    parameters, 
    @"^\s*num_ctx\s+(\d+)", 
    RegexOptions.Multiline);
```
I give it a glimpse and quickly decide I don't want to think about it much more. Let's just try it out.

I start working on the `HandleShowContextCommand` method. Determined to make it pretty solid. No cop-outs, I want to do the best effort I can of retrieving the `num_ctx` value and also show where it is coming from. I start hacking away.

1. I first deal with `AdditionalProperties` and see if I can finagle the value out of there. If so, we use that, if not we continue. This is relatively easy thanks to the `TryGetValue` method. It's still not great that we're using a nested `if`, but I don't want to combine them either, that would be even more unreadable. I accept the ugliness and continue. 
2. Next is our nemesis, the `Parameters` string. Luckily, Gemini has provided us with a secret weapon so this is now fairly straightforward. We just `TryMatch` and see if we can fish anything useful out of there. Again we have this nested `if` which hurts my soul, but I decide not to worry too much and continue.
3. Now we get to the environment, this one is refreshingly simple. Just request it and see if it's not `null` or whitespace. 
4. I realize there's a few sneaky other ways where Ollama can get its `num_ctx` value from: the settings in the app or automatic assignment in the absence of all other possibilities. I briefly consider looking into getting the value that is defined by the slider in the settings UI. However, I don't immediately find an obvious way to get to it and I think the method is already getting a bit ridiculous. I decide to implement a more general message telling the user about the settings UI and the automatic assignment. I think that is good enough for now.

> There might be an additional way where the `num_ctx` value may be coming from, but I didn't dive into this rabbit hole. There's apparently something called a "native architecture maximum" which might be part of the model itself. I'm not sure if we should investigate this further (to be determined). 

Finally, we have a somewhat decent `/context` (show) implementation. It can report from requests, model parameters and environment variable in that order. It has a reasonable fallback (at least I think so). Let's try it out:
```
> /context
Context size is 8192 (environment variable).
```
This model has no `num_ctx` baked in as far as I can tell so this seems correct, I 
have `OLLAMA_CONTEXT_LENGTH` set to 8192, and it is reported here correctly.

I try to set it explicitly for future requests:
```
> /context 128
Request context size set to 128.
> /context
Context size is 128 (chat properties).
```

It reports correctly that the context size is now taken from the chat properties. The new value is correct. Is it applied? Does it do anything? To be honest, I'm not sure. There's only one thing to do, experiment.

From a little bit of initial testing my gut tells me that the `num_ctx` mainly affects how much the model can actually remember of our conversation. Two things I notice at first:
* Its memory is way shorter, I'm expecting a model like `qwen3.5:4b` or `gemma4:e4b` to remember something that was mentioned two/three turns ago (at least, this has been my experience so far using a limit of 8192).
* Answers are way snappier. I often see response times up into the 10's of seconds. Using a tiny context window causes a (thinking) model come to a conclusion much faster.

I start a conversation with `clio` (a custom `gemma4:e4b` model). For reference, here are her settings:
```
FROM gemma4:e4b

PARAMETER temperature 0.8
PARAMETER top_p 0.9

SYSTEM """
... (snipped) ...
"""
```

I removed the `num_ctx` parameter that I used for earlier testing. She has a custom system prompt but nothing special. Just to give her a bit more personality. My goal is to see how the context size affects the conversation. We'll perform a reference test first, we are using the environment context size:
```
> /context
Context size is 8192 (environment variable).
```

I remember to switch to `clio:latest` this time. Last time I spend a minute wondering why I got a very cold answer, but it turned out I forgot to switch models, I was talking to `qwen3.5:4b` instead.

```
> /model clio:latest
Model set to clio:latest.
```

Check the context and history, just to make sure:
```
> /context
Context size is 8192 (environment variable).
> /history
>
```

Context, check, history empty, looks good. First turn, I ask her to remember a word:
```
> Hey Clio, I want you to remember this word: "pineapple".
```

On turn two, I don't mention the word, but I ask her to do something else. My goal is to produce a significant amount of words in the response.

| Turn | First thought | First text | Note | Context |
|------|---------------------|---------------------|-------|---------|
| 1    | 13s                | 28s                 | Cold | 8192 |
| 2 | 572 ms| 13s|  | 8192| 
| 3 | 599 ms | 15s | | 8192 |
| 4 | 795 | 10s | | 8192|

At turn 4, I asked her to remember the word "pineapple". She did so perfectly.

Now, if my hunch is correct, we will see much poorer results with a smaller context window. Let's change it to something absolutely ridiculous:
```
> /context 32
Request context size set to 32.
```
I proceed talking like normal in turn 5.
| Turn | First thought | First text | Note | Context |
|------|-----------------------|------------------|-------|---------|
| 5    | 14 s                | 22 s                 | Cold | 32 |

And in turn 6 I ask her to remember another word, "blueberry" this time.
| Turn | First thought | First text | Note | Context |
|------|-----------------------|------------------|-------|---------|
| 6    | 446 ms                | 9 s                 |  | 32 |

I chat for one turn.
| Turn | First thought | First text | Note | Context |
|------|-----------------------|-----------------|-------|---------|
| 7    | 397 ms                | 8 s                 |  | 32 |

And I ask her to remember. She utterly fails. Although she manages to weasel her way out with a decent response. It's clear she totally forgot about "blueberry".

Let's turn the context back up. Set and verify:
```
> /context 8192
Request context size set to 8192.
> /context
Context size is 8192 (chat properties).
```
I tell her to remember two words this time and then proceed to chat with her about unrelated topics. Then, after another 4 turns I ask her to remember the two words. She did perfectly. So I'm feeling quite confident in my hypothesis that `num_ctx` affects the fact **how much** a model can remember of the conversation.

### Context size
This is still not a completely settled issue. I'm not sure in what order to evaluate the possible origins of context size. Querying the context size via `LoadRunningModels` is more accurate, but we need to unload models, or wait on the Ollama unload timeout in order to see the new values. 

Currently, we have this sequence:
1. Query for running models, report its value if it's running.
2. Check `ChatOptions.AdditionalProperties` (awkward).
3. Use Ollama's `ShowModelAsync` API and go via the `Parameters` string (even more awkward).
4. Check the environment. Note that this is the **Clio CLI** environment, not necessarily Ollama's environment. 
5. Give up and try to give some kind of helpful "look here" message.

### Building and testing `system` commands
This was probably the easiest of the bunch. I added a `/system` command that just shows the currently active system prompt (and its source). And we can now set the prompt as well. I just concatenate all the extra arguments and pretend it's a coherent system message. It seems to work well. 

And yes, overriding the system prompt via the `Instructions` property completely changes the personality of the model. I was able to test out various personalities using the `clio:latest` model and just overwriting her prompt. She completely forgot who she was and basically started behaving like a default `gemma4:e4b` model (inline with the request-based system prompt).

## What I learned
* I had to investigate a little bit on how to get/set the `num_ctx` value. The `Microsoft.Extensions.AI` has no dedicated API for this. Turns out we can use `ChatOptions.AdditionalProperties` in conjunction with the `AddOllamaOptions`.
* Setting the model was relatively easy. I'm using the same Ollama client and just passing it along as two different interfaces. We might want dependency injection at some point but for now I think this is a decent compromise.
* The command handling inside the top level loop was getting a bit out of hand. I considered a few approaches to clean up the command handling but eventually settled on a somewhat light-weight option that utilizes C#'s new discriminated unions. The top level now looks a lot cleaner.
* As part of this refactoring, I also introduced more command handler methods so the mapping between command and handler is a bit more straightforward. Commands contain the data for the request, handlers are responsible for validation and executing the appropriate actions.
* Showing the actual context size is not super trivial. There are at least three places where this value can come from, and we need to check all of them in the right order.
* The `qwen3.5:4b` models are more capable than I initially gave them credit for. She is incredibly effective at spotting anomalies and figuring out a reasonable outcome. It was entertaining but also educational to investigate her internal reasoning. 
* Played around a bit with `smollm2:360m` and it already seems vastly more capable than its smaller `135m` variant that we have been using so far. I'm not sure if it is similarly hilarious though, needs more investigation!
* I'm happy to include the origin of the `num_ctx` for the `/context` command. Immediately seeing where that value came from was useful during development of this step and I imagine it will be useful going forward.
* I got to dig into the internals of `IChatClient` as well as the `IOllamaApiClient` trying to fish up some information that isn't super readily accessible.

## Random
* I'm glad I implemented the `/show-parameters` command. I might extend/generalize (to show more info) it or implement similar commands in the future to show particular groups of metadata about the model.
* Sadly no slender leg shenanigans this time around. Hopefully next time!

Hah, the Hugging Face obsession, thank you for sharing that little secret, that was very witty, insightful and I really appreciate you pointing it out!
```
> /system default
Request system prompt cleared.
> /system
You are a helpful AI assistant named SmolLM, trained by Hugging Face
```

## Next

Step 8: show thinking, token counts and speed properly.
