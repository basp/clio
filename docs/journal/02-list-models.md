# Step 2: List the installed models

## Goal

Clio lists the models installed in Ollama. When Ollama is not running, it says so in one clear sentence instead of showing a stack trace.

This is the first time Clio talks to something outside itself, so it is also the first time something outside our control can fail.

## The new idea: waiting without blocking, and expecting failure

**Async.** Asking Ollama for its models is a network call, even on the same machine. `ListLocalModelsAsync` does not return the models. It returns a `Task`, which is a promise of models later. `await` pauses our code until the answer arrives, without keeping a thread busy.

It makes no visible difference in this step. It matters at step 11, when the screen has to keep reacting while a model is answering. Using it from the start avoids rewriting everything then.

**Expected and unexpected failures.** Ollama not running is normal: everyone forgets to start it sometimes. A bug in our code is not normal. They deserve different treatment:

- **Expected:** catch that specific exception, and tell the user what to do.
- **Unexpected:** do not catch it. The stack trace is what helps us find the bug.

So catch `HttpRequestException`, and not `Exception`. Catching everything would report our own bugs as "Ollama is not running".

**A trap:** OllamaSharp has a method called `IsRunningAsync`. It sounds like it returns `false` when Ollama is not running, but it throws the same exception as any other call. Asking for the models and handling the failure is simpler, and avoids asking twice.

## To do

1. Add the OllamaSharp package. Microsoft.Extensions.AI comes with it, but waits for step 3.
2. Clear the experiments out of `Program.cs`. They are kept in the step 1 journal and in Git.
3. Create an `OllamaApiClient` for `http://localhost:11434`. It holds a network connection, so make sure it is disposed.
4. Get the models and print one line for each: the name, and the size in a readable unit.
5. When Ollama cannot be reached, print one sentence that says what is wrong, which address was tried and what to do. End with a non-zero exit code, so that scripts can see it failed too.
6. Update the status line in the README.

Keep it in `Program.cs`. There is no need for classes or settings yet (decision 5).

## Questions to answer while building

- `Size` is a number of bytes. Do you divide by 1000 or by 1024? Compare with `ollama list`.
- In which order should a long list appear?
- Model names and error messages come from outside. How do you print them safely? See step 1.

## Try to break it

- Quit Ollama and run Clio. How long does it take before the message appears?
- Check the exit code with `$LASTEXITCODE`, once with Ollama running and once without.
- Use a wrong port, such as 11435. Is the message still true?
- Use the address of a website, such as `https://example.com`. Ollama is not what answers now. What happens, and is the message still true?
- Temporarily catch nothing at all. What would a user have seen?

## Done when

- [x] The list matches `ollama list`
- [x] Without Ollama, there is one clear message and no stack trace
- [x] The exit code is 0 on success and something else on failure
- [x] You can explain why we catch `HttpRequestException` and not `Exception`
- [x] The build gives no warnings
- [x] The code and this entry are committed

## What happened

We added an invocation using the bare `OllamaApiClient` to request the current local models.
We explicitly didn't ask for running models because we want to know if **Ollama is running**, not if any
particular model is warmed up. We added an explicit `try-catch` to catch only `HttpRequestException` so that
we don't confuse Ollama connection exceptions with any other exception that might occur on our side.

I explicitly choose to use `Humanizer` to deal with value representation in the user interface. Primarily because
it's pretty good and secondary because it's just very good. It looks like it treats 1KB as a kibibyte (i.e. 1024 bytes) which is 
not inline with the `ollama list` command which ~~seems to treat~~ treats 1KB as 1000 bytes. 

Unfortunately, Humanizer doesn't support *true* kilobytes out of the box, so I made deliberate decision to accept this discrepancy for a few main reasons:
1. I don't want to clutter up the code with display helpers at this point. This was the main reason for using Humanizer in the first place.
2. Adoption of the standards around byte sizes happened relatively recently and even Windows still presents byte sizes as powers of 1024 while labeling them as `KB`, `MB`, etc.
3. Since I am on Windows this fits my worldview. 

## What I learned

Catching only `HttpRequestException` is a good idea. It makes it clear that we expect Ollama to be 
running, and that if it isn't, we can handle it gracefully. It also makes it clear that if we get 
any other exception, it's a bug in our code. It also makes sure that we are in a good position to send
a warm-up request (assuming a known model).

Delegating the size formatting to `Humanizer` is a good idea. It makes it clear that we expect to have
a friendly package. And it relieves us from some work that we really don't want to do ourselves.

Returning non-zero codes on failure is good, I often use PowerShell to run scripts and this might help.

Trying to break it I found that I forgot to interpolate the correct Ollama address in the error message. I fixed that.
Using a wrong port or website seems to yield the same error message, it tells the user that Ollama cannot be reached at the given uri.
Without the `try-catch` users would see the raw exception:
```
Unhandled exception. System.Net.Http.HttpRequestException: Response status code does not indicate success: 404 (Not Found).
   at System.Net.Http.HttpResponseMessage.EnsureSuccessStatusCode()
   at OllamaSharp.OllamaApiClient.EnsureSuccessStatusCodeAsync(HttpResponseMessage response)
   at OllamaSharp.OllamaApiClient.SendToOllamaAsync(HttpRequestMessage requestMessage, OllamaRequest ollamaRequest, HttpCompletionOption completionOption, CancellationToken cancellationToken)
   at OllamaSharp.OllamaApiClient.GetAsync[TResponse](String endpoint, CancellationToken cancellationToken)
   at OllamaSharp.OllamaApiClient.ListLocalModelsAsync(CancellationToken cancellationToken)
   at Program.<Main>$(String[] args) in D:\dev\clio\src\Clio\Program.cs:line 10
   at Program.<Main>(String[] args)
```

~~Which is not great, but it's also not the end of the world. The new response is much better though.~~

Which is not great. I added two catch clauses that differentiate on the returned `StatusCode` to determine a failed connection or a `404 Not Found` response. The output will be slightly different based on which `catch` clause is matched. 

## Next

Step 3: ask one fixed question and print the answer, using `IChatClient`.
