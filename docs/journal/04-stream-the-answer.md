# Step 4: Stream the answer

## Goal

The answer appears on the screen while the model is writing it, instead of all at once at the end.

### Instinct on streaming with thinking models
> Note: written before doing any step 4 work.

My guess is that the first words won't appear much sooner than in step 3 where we didn't use streaming. My reasoning is, for a thinking model, a large chunk of the time is spent in the thinking phase where the model is deliberating with itself. Actually outputting the final response is a relatively small part of the task.

However, the thinking messages will probably arrive earlier on the response stream. But I don't consider these part of the actual response, to me, they are more like metadata. However, I concede there is a counterargument to be made there.

To me, it seems like the main benefit of streaming (using `IAsyncEnumerable<ChatResponseUpdate>`) is that it allows the user to see the answer as it is being generated, rather than waiting for the entire response to be generated before seeing anything. This can be useful for providing feedback to the user and for allowing them to cancel the request if it takes too long.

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
Task is a promise, and to be honest, nowadays, almost like a primitive in the runtime. It is a delayed result that can be passed around. The API is relatively composable so you can chain and combine them.

## What I learned
While the model does seem to get properly layered into dedicated GPU memory, it seems like my computers just can't get the data to the GPU fast enough to *really* give it a good spin. Although `ollama ps` reports 100% GPU most of the time, in task manager, my GPU is barely working. I do see the memory get claimed on a cold start and, it's also properly cleaned when Ollama unloads the model. 

An `IAsyncEnumerable` is a lazy stream of lazy results. Conceptually, an `IEnumerable` is a **lazy** stream of values. Traditionally these are eager values that compute when the `Current` value is requested. An `ISyncEnumerable` provides a **lazy** stream of **lazy** values. So not only the enumerator is lazy, the values are delivered as lazy values too.

Now, calling these values **lazy** might not be the correct terminology but conceptually it feels like what is happening.

## Next

Step 5: a conversation, where the model remembers what was said before.
