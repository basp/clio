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

1. Choose a small model for this step, such as the `smoll2m` variant (decision 6).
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

- [x] A fixed question gets an answer
- [x] Only one line mentions `OllamaApiClient`
- [x] A misspelled model name gives a message that is true
- [x] You can explain what `IChatClient` gives us
- [x] The build gives no warnings
- [x] The code and this entry are committed

## What happened
### Unavailable model
Misspelling the model name used to give a misleading error message. Now it asks the user to review both the address and the model name.

### Same question twice
I'm certainly no LLM expert but as far as I know they use a seed value to somewhat randomize their answers. This means that asking the same question twice can lead to (sometimes - in the case of `smoll2m:135m` at least) wildly different responses. Generally, with more capable models, you're likely to get similar answers. How similar they are depends mostly on other parameters such as `temperature`, `top-p` and `top-k`.

In theory, supplying the same question over and over with the exact same seed value and parameters should yield the same response every time. However, by default, when Ollama sees an "uninitialized" seed value it will generate a random seed and pass this along to the model.
 
#### Some anecdotal results
During testing, I used `smoll2m:135m` and `qwen3.5:4b` to compare their responses to the same prompt: 
```
Write a sentence about a duck.
``` 
Using `smoll2m:135m`, a request usually takes around 2 seconds on a cold start, and in the range of 500 milliseconds when Ollama has already warmed up the model. A request usually is in the range of 65 tokens on average. However, there was at least one weird result where the request took **13 seconds** and ended up using **3194** tokens. In this case, `smoll2m:135m` started its response promisingly but then ended up spewing a few thousands worth of tokens as `joyful` responses:
```
A young duck, its plumage a vibrant turquoise, basking on a sunny day, as it chirped contentedly, its beak quivering with pleasure as it flapped its wings, a gentle breeze rustling through its feathers, leaving behind a symphony of sounds, a melody of life, a symphony of life, a beautiful, joyful, and serene melody of life, a joyful, joyous, joyous, joyful, joyful, ... (repeat a few hundred more times)
```

I have seen this happen before, especially with super tiny models such as `smoll2m:135m`, so I suspect this is just a quirk of the model and not something to immediately worry about. I can't remember seeing this behavior with models like `qwen3.5:4b` and `gemma4:e4b`.

### Thinking models
These models are an order of magnitude (and then some) larger than the tiny 135 million parameter `smoll2m`. Which means that requests will inherently take longer just for the layering process.

The thinking itself also causes the model to debate with itself which takes time and tokens. As a consequence, requests using such a model take **significantly** longer and (at least when comparing `qwen3.5:4b` to `smoll2m:135m`) use up at around 10x more tokens on average.

Using `qwen3.5:4b`, with the same prompt as before, a cold request takes around 16 seconds. When Ollama is warmed up, the same request takes about 10 seconds.  A typical request will require (on average) around 900 tokens.

### When the HTTP client times out
I ran into a sort of luxury problem when trying to get the Ollama http client to time out. Turns out it's not *that* easy to get a model like `qwen3.5:4b` to take more than 100 seconds to respond on my current machine.

However, we can easily work around this by configuring the `OllamaApiClient` with our own custom `HttpClient` instance. We deliberately set the timeout on this instance to a very low timespan (2 seconds) to ensure our request times out.

With this I was able to consistently get the request to time out in order to observe the exception. Turns out we get a `System.Threading.Tasks.TaskCanceledException` exception with an inner exception of type `System.TimeoutException`. We can catch this exception by adding an appropriate `catch` clause.

I have decided to catch this exception for now because we can reasonably expect this to happen, so I don't consider it a very exceptional situation for us. In the future, we might consider doing something more sophisticated than just writing an error message in the terminal.

## What I learned
### Pros and cons of using `IChatClient`
Using `IChatClient` versus `OllamaApiClient` means we lose a few things. Notably, we lose access to management features of the Ollama API (such as `ListLocalModelsAsync`). Also, we lose interfaces to some of the Ollama-specific features, notably the `/systemone` endpoint (although we can of course implement our own custom client). 

The `Microsoft.Extensions.AI` package describes a general chat client, so anything that is specific to Ollama won't be part of its interface surface.  

However, the payoff is that we can use the same application with any chat provider, not just Ollama. This means we can easily switch between providers, and we can easily add new providers in the future. And more importantly, we have a well-defined and ready interface that we can use for our tests.

If we want to change to a different provider in the future, only the `using IChatClient chatClient = ...`  needs to be changed. 

### Obtaining usage information
Usage info is available via the `Usage` property on the `ChatResponse` instance. The property is nullable, so we probably should not assume it will always be populated. However, if it is populated, it contains all kinds of useful information that will help us (and other users) understand how the model is performing. It will also allow us to spice up the UI (by presenting this info in a nicely styled fashion).

### Differences between models
Comparing `smoll2m:135m` and `qwen3.5:4b` is not a fair comparison. These models have vastly different capabilities. However, it does provide a good instinct on how different and differently sized models perform, both in the quality of their responses and in the time it takes to generate them. In this case, the most important lesson for me was that it is very much worth to properly evaluate a model and make sure you pick the right model for the right job. 

I think quality versus speed is probably the most important consideration here (as it usually is). However, the number of tokens used is probably also important if you are paying for the tokens (i.e. using a commercial host).

Of course, especially for local models, available hardware will be a limiting factor on what models are actually viable or available to run.

### Don't ask small models complicated questions
Small models perform well with simple prompts and basic requests for text, and even then, they sometimes get stuck (more often than bigger models in my experience). If using these for actual work, it might be worth considering some resilience options such as retries, specific timeouts and circuit breaking in order to make working with them a bit more robust.

## Next

Step 4: show the answer while it is being generated.
