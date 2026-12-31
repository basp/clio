# Step 4: Stream the answer

## Goal

The answer appears on the screen while the model is writing it, instead of all at once at the end.

### Instinct on streaming with thinking models
> Note: written before doing any step 4 work.

My guess is that the first words won't appear much sooner than in step 3 where we didn't use streaming. My reasoning is, for a thinking model, a large chunk of the time is spent in the thinking phase where the model is deliberating with itself. Actually outputting the final response is a relatively small part of the task.

However, the thinking messages will probably arrive earlier on the response stream. But I don't consider these part of the actual response, to me, they are more like metadata. However, I concede there is a counterargument to be made there.

To me, it seems like the main benefit of streaming (using `IAsyncEnumerable<ChatResponseUpdate>`) is that it allows the user to see the answer as it is being generated, rather than waiting for the entire response to be generated before seeing anything. This can be useful for providing feedback to the user and for allowing them to cancel the request if it takes too long.

#### Update
> Note: Written after doing step 4 work.

So was my prediction right? I think so. Especially with our current implementation using `ToChatResponse`. But comparing times seems to confirm my initial hypothesis.

The table below shows the duration values from previous step (`03-one-question`) compared to the **first text** values that we observed during this step. This is not a 100% fair comparison, but it will be sufficient for our purposes. The values were measured with a warmed up model.

| Model | Streaming | Non-streaming |
|-------|-----------|---------------|
| smollm2:135m | ~150 ms | ~500 ms |
| qwen3.5:4b | ~12 s | ~10 s |

Somewhat counter-intuitively, streaming is slower for a thinking model like `qwen3.5:4b`. However, keep in mind that we now are outputting each and every thinking token as the responses arrive, certainly not a super cheap operation. And doing things `async` doesn't automatically mean that they are faster.

With a non-thinking model like `smollm2:135m` we do see an improvement. The total duration of streaming the complete response is still in the range of about 500 milliseconds. However, the **time to first text** is significantly faster.

##### Main takeaway
The main benefit for a thinking model is that we can start updating the UI **much** faster since we can start acting on the thinking chunks as they arrive. Even simply outputting the tokens as is makes the whole client feel more responsive.

For a non-thinking model, we don't have to wait for the whole response, so we can immediately start outputting. Initial testing suggests that this can cut the time to first text in half.

#### What matters most?
From a user perspective, streaming is obviously superior to non-streaming. These LLM calls easily can take tens of seconds and sometimes even minutes. Being able to see *something* is much better than nothing. 

If a streaming request is a little bit slower overall for a thinking model, the fact that we can show thinking status alone gives the user some indication that the model is actually progressing.

For a non-thinking model the experience might even be more improved since we can start outputting the answer as soon as the tokens arrive. This seems beneficial, especially for long answers.


## The new idea: a sequence that takes time

`GetResponseAsync` returned a `Task`: one result, later. `GetStreamingResponseAsync` returns an `IAsyncEnumerable`: many results, each arriving when it is ready. `await foreach` handles them one by one, and waits in between without blocking.

Each result is a `ChatResponseUpdate`, a small piece of the answer. That changes three things:

- **There is no complete answer until the end.** The token counts and the finish reason arrive in the last pieces. To get the same `ChatResponse` as in step 3, keep all the updates in a list and combine them with `ToChatResponse()`.
- **It can fail halfway.** In step 3 you got an answer or an error. Now you can get half an answer and then an error.
- **The timeout means something else.** With streaming, the `HttpClient` timeout only covers the wait until the answer starts. After that it no longer applies, so a long answer is not cut off. An endless one is not cut off either.

## To do

1. Replace `GetResponseAsync` with `GetStreamingResponseAsync` and `await foreach`.
2. Print the text of each update as it arrives. Use plain text, and no line break after each piece.
3. Measure two times: until the first text appears, and until the end.
4. Keep the updates, combine them at the end, and print the same information as in step 3.
5. Update the status in the README.

## Questions to answer while building

- Why is printing each piece as markup even riskier than printing a whole answer as markup?
- Which of the two times matters most to someone looking at the screen?

## Try to break it

- Set the timeout to 2 seconds again and ask for a long answer. What is different from step 3?
- Quit Ollama in the middle of an answer. Which exception do you get, and do we catch it? How does the screen look?
- Ask a thinking model. Something is arriving, but do you see anything? Look at what the updates contain.
- Ask the smallest model often enough, and it may start repeating itself again. What stops it now?

You do not have to solve the last two here. Showing the thinking is step 8, and stopping an answer is step 6.

## Done when

- [x] Words appear as they are generated
- [x] Both times, the token count and the finish reason are shown
- [x] Losing the connection halfway gives a clear message
- [x] You can explain the difference between `Task` and `IAsyncEnumerable`
- [x] The build gives no warnings
- [x] The code and this entry are committed

## Answers
### Markup chunk risks
Printing each chunk as markup is even riskier because we have no control over how the individual tokens are printed unless we really sanitize them. Chunks might contain all kinds of suspected markup tokens and interlacing them in a streamed response will be a debugging nightmare.

### Task versus `IAsyncEnumerable`
Task is a promise and, nowadays, almost like a primitive in the runtime. It is a delayed result that can be passed around. The API is relatively composable so you can chain and combine them.

An `IAsyncEnumerable` is a stream of values. Because it is asynchronous, the `await` keyword can be used and the client is free to perform additional work while the enumerator is fetching the next value.

## What happened
Quitting Ollama **during** a response gives an `IOException`. We added a `catch` clause to handle this. 

I wasn't able to get `smollm2:135m` stuck in a repeating loop. But after doing some research, the most likely outcome streaming is that the call finishes cleanly with a `200 OK`. If `num_predict` or `num_ctx` is hit during generation, the finish reason should be `ChatFinishReason.Length` (when using `Microsoft.Extensions.AI`).

### GPU usage
We did some side investigations around GPU usage and hardware limits. Most of the findings are documented in the `00-starting-point` journal entry. Task manager wasn't showing any GPU usage, so I ran an experiment using `nvidia-smi -l 1` while asking `qwen3.5:4b` for a long answer. Turns out that the GPU **is** being used. After sending the request to Ollama, **GPU-Util** in SMI immediately jumps up to 85% and stays there until the final response is ready. It falls back to idle (~2%) immediately after. 

## What I learned
~~While the model does seem to get properly layered into dedicated GPU memory, it seems like my computers just can't get the data to the GPU fast enough to *really* give it a good spin. Although `ollama ps` reports 100% GPU most of the time, in task manager, my GPU is barely working.~~ I do see the memory get claimed on a cold start and, it's also properly cleaned when Ollama unloads the model. 

Update: the windows task manager's default graphs don't include the engine that does the LLM work. An eval rate of 72 tokens/s already shows that the card is working hard. Run `nvidia-smi -l 1` during a long answer and look at **GPU-Util** (top right). 

Conceptually, an `IEnumerable` is a stream of values that a client can pull in (read) on demand using an enumerator. The difference between a normal `IEnumerable` and an `IAsyncEnumerable` is what the client can do while the enumerator is fetching the next value.

In the case of `IEnumerable`, when the client requests the next value in the stream, the operation is synchronous. In other words, the client has to wait for the enumerator to obtain the next value in the stream. In other words, the enumerator is doing its work **on** the client's thread. The client has to wait before it can do anything else.

In the case of an `IAsyncEnumerable`, the client does not have to wait on the enumerator to fetch its next value. The client can continue processing **while** the enumerator is performing the work on a background thread. It can do other things in between fetching subsequent values.

The `async` keyword is syntactic sugar that tells the compiler to build a state machine so that the client and enumerator stay synchronized. 

### Chat response contents
I also got some experience inspecting the `Contents` property and playing around with that. I got a little bit confused about how results are returned, but I think I'm starting to understand it. I will probably need more experience and practice to fully internalize the model.

Be careful about interlacing results in the output, this might get confusing if not handled correctly.

### Breaking it
Now, with streaming enabled, the first (thinking) updates of `qwen3.5:4b` usually arrive well before a second has passed. So even using a small timeout value of 2 seconds for the HTTP client doesn't make the response fail.

Caveat, on a cold start, it still can take a while for Ollama to layer the model and in this situation, it's likely that the request will still timeout (if using a small timeout value). However, if the model is warmed up, and when streaming a response, the response chunks arrive a lot quicker.

## Next

Step 5: a conversation, where the model remembers what was said before.
