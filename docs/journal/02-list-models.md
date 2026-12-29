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

- [ ] The list matches `ollama list`
- [ ] Without Ollama, there is one clear message and no stack trace
- [ ] The exit code is 0 on success and something else on failure
- [ ] You can explain why we catch `HttpRequestException` and not `Exception`
- [ ] The build gives no warnings
- [ ] The code and this entry are committed

## What happened

*To fill in.*

## What I learned

*To fill in.*

## Next

Step 3: ask one fixed question and print the answer, using `IChatClient`.
