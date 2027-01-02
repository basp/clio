# Step 5: A conversation

## Goal

You type a message, the model answers, and you can keep going. The model remembers what was said before.

## My prediction
After ten questions and answers, does the time until the first update grow, shrink or stay the same? Why?

### Instinct
> Written before doing any step 5 work.

I think for a non-thinking model like `smollm2:135m` the time until first update might increase a little bit but not by much. Not in a way that would affect the overall user experience. I suspect it will find a first vector soon enough and then just start blindly following a path until it hits some kind of internal or external limit.

For a thinking model like `qwen3.5:4b`, I suspect that the time **will** increase in a significant way. My instinct is that a more complex prompt will lead to longer internal debates (thinking time). If this is the case, it should affect the time until the first actual response chunk arrives.

### Findings
> Written during or after doing some step 5 work.

For a thinking model like `qwen3.5:4b` the **time to first update** stays pretty consistent around 500 ms throughout the conversation. But this is just the start of the thinking phase. The **time to first text** tends to increase as the stories get more complex. I don't think this is necessarily the cause of a *longer* prompt. I think a very long prompt that boils down to a simple ask will still invoke a swift response. Conversely, a short but complicated prompt can cause a very long thinking phase.

However, during a longer chat session, the model has to keep track of what is what, who is who and the topic and subjects of the conversation. In this circumstance, especially when the user is not always perfectly clear, the model might lose track of one or more of these context variables. And in general, it has to reason a lot more to keep track of them. Don't be surprised to see **lots** of `*Wait, ...*` messages in the thinking output when the model is self-correcting.

The chat history gets longer and the model often has to reason more deliberately in order track the events and who is who of the fictional stories. For a relatively small model like `qwen3.5:4b`, it does a reasonably good job of playing along as a fictional character. And it can handle surprisingly long conversations (at least it does a lot better job than I expected). Even after a relatively long session, **time to first text** is still under 30 seconds, which I find acceptable given my hardware.

I've added some more findings and actual metrics to the **What I learned** section below.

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
* If an answer fails and the question is already in the list the question should remain there - it has already been asked. To continue we should ask the model to "try again" or something similar; not pose the same question again. **Update 2026-02-01:** I have changed my mind, on a failed or cancelled turn, no messages will be preserved in the history. See also `decisions.md` (`#9`).
* The prompt **will** grow. How much it will grow depends on what you're doing though. Under normal circumstances, assuming similarly sized turns, it grows linearly. The cumulative amount of input submitted grows quadratically. Prompt caching can substantially reduce how much of that input needs to be processed again.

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

## Done when

- [x] The model remembers something from two turns ago
- [x] A failed answer does not end the program, and the conversation still works afterward
- [x] Input and output tokens are shown for every turn
- [x] You can explain where the memory is
- [x] The build gives no warnings
- [x] The code and this entry are committed

## What happened
At one point, during a longer conversation, **Qwen**'s internal reasoning seemed to lose track of the conversation, and it started wondering about what the last prompt was. This made me question the integrity of the history (the `ChatMessage` list) that I was passing along. So I added a `WriteHistory` method that prints the history **before** sending the request to the chat client. The `WriteHistory` method seems to show that the history is intact and in the expected order. So I suspect this lost state might be us pushing beyond the context window.

### smollm2:135m
My first prompt:
```
Write me a small song about a bird.
```

It didn't go well. The model started off promisingly:
```
"Oh, the songs of the birds. They sing so sweetly, like the flowers of spring."

I have a song for you:

"Oh, the songs of the birds. They sing so sweetly, like the flowers of spring.

"The birds sing in the morning,

"As I wake up,

"They sing in the afternoon,

"As I lay in bed,
```

But then it turned from a small song into a **very long** song as it kept repeating the same two lines:
```
"The birds sing in the morning,

"The birds sing in the afternoon,

"The birds sing in the morning,

"As the birds sing in the morning,

"The birds sing in the afternoon,

"The birds sing in the morning,

"The birds sing in the afternoon,

"The birds sing in the morning,

"The birds sing in the afternoon,

"The birds sing in the morning,

"As the birds sing in the morning,
```
I let it continue for a while, but it didn't look like it was going to stop anytime soon so eventually I killed the process. I felt like it was just going to flood my terminal buffer.

I don't know what `smollm2:135m`'s obsession with slender legs is though. I didn't tell it to be lewd (I swear).

Turn 1:
```
> Please write me a short sentence about a duck.

---
A duck is a magnificent creature with long, slender legs, a distinctive white-and-black plumage, and a distinctive bill. It has a long, curved beak and a short, pointed tail, and its wings are strong and webbed.
---

First update  : 237 milliseconds
First text    : 237 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 40
Output tokens : 50
Tokens used   : 90
Duration      : 617 milliseconds
```

Turn 2:
```
> Ok do you remember the subject of the previous turn?

---
I do remember the subject of the previous turn. It was a duck, and it had a head and a tail. It was a beautiful creature with all the characteristics I had in mind.
---

First update  : 1 second, 629 milliseconds
First text    : 1 second, 629 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 111
Output tokens : 39
Tokens used   : 150
Duration      : 1 second, 792 milliseconds
```
As a sidenote, I'm glad it had a head and a tail, would've been a bit of a strange duck otherwise.

On turn 3 I ask it how a duck can befriend a cat:
```
> Maybe the duck could befriend a cat? How would that happen?

---
Well, yes, it could be. A duck could befriend a cat by mimicking a cat's body language or behavior. A duck might use body language to show that it is friendly and welcoming to the cat, and the cat might feel safe and content with the duck's kindness.
---

First update  : 68 milliseconds
First text    : 68 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 174
Output tokens : 58
Tokens used   : 232
Duration      : 415 milliseconds
```

It's actually a pretty decent answer for such a humble model. Next, I suggest to give the duck a name:
```
> Let's give the duck a name, he's called "Joey".

---
That's a clever name. Joey is a duck with a soft, pinky color and a long, slender leg. He has a long, curled tail and a distinctive bill that looks like a tongue. Joey is a friendly duck who loves to spend time with cats.
---

First update  : 73 milliseconds
First text    : 73 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 257
Output tokens : 58
Tokens used   : 315
Duration      : 450 milliseconds
```
Now the duck (Joey) has only one slender leg, apparently. I'm not sure what happened to the other one. Is it gone? Or maybe it's not slender anymore? Anyway, it's hilarious to see `smollm2`'s obsession with slenderness.

I attempt to give the cat a persona as well:
```
> Let's give the cat a name as well, it's a black cat, she's named "Cloe"

---
That's a beautiful name for Cloe. She's a black cat with a distinctive black tail and long, slender legs. She loves to run and play with other cats.
---

First update  : 92 milliseconds
First text    : 92 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 348
Output tokens : 36
Tokens used   : 384
Duration      : 380 milliseconds
```
And again with the slender legs. Hehe, I guess whoever trained this model had a real obsession with tails and slender legs. Maybe he or she was into furries?

I then proceeded by asking the model why it's so obsessed with slender legs and tails. I add in some other random questions and a few turns later I ask it to remember the duck (Joey):

```
> Ok do you remember the duck from a few turns ago?

---
I remember that duck! It had a funny, curly tail and a big, black nose. But now it's really busy with all the other ducks. It's really cute. So, I guess I'll have to keep an eye on Joey and Cloe, they're getting a lot of attention from other cats!
---

First update  : 74 milliseconds
First text    : 74 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 713
Output tokens : 66
Tokens used   : 779
Duration      : 433 milliseconds
```
It seems to remember something at least. Considering the size of the model, I'm moderately impressed at this point. It even mentions Cloe the cat. We can see though the model starts to hallucinate a few things. Suddenly the duck has a **curly** tail and a **big, black nose**.

I ask a few other random questions and then ask it about Cloe the cat:
```
> What color is Cloe?

---
Cloe is a black cat, and she loves to run and play with other cats. She's a friendly and playful cat, always looking up at Joey and Cloe. They love to make new friends and are very affectionate.
---

First update  : 89 milliseconds
First text    : 89 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 868
Output tokens : 48
Tokens used   : 916
Duration      : 526 milliseconds
```

At this point, the model is really getting off the rails. It does remember the cat (somewhat) and is able to tell me that it's a black cat. It is even able to bring Joey (the duck) into the story but then starts hallucinating quite badly. They are looking up to themselves? Right. Still though, not too shabby for a small model. 

However, it goes downhill from here, I ask about Joey (the duck):
```
> What color is Joey?

---
Joey is a black cat, and he loves to chase squirrels and play with other cats. He's a kind and gentle cat who always looks up at Joey and Cloe. They love to make new friends and are very affectionate.
---

First update  : 73 milliseconds
First text    : 73 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 932
Output tokens : 49
Tokens used   : 981
Duration      : 382 milliseconds
```
And suddenly it starts proclaiming that Joey is a black cat. It was a pinkish duck with slender legs a few turns earlier. Still they are looking up to themselves. Not great.

I try to correct it:
```
> No, Joey is a duck. Remember? It's the duck from a few turns earlier.

---
No, Joey is a black cat, and he loves to chase squirrels and play with other cats. He's a kind and gentle cat who always looks up at Joey and Cloe. They love to make new friends and are very affectionate.
---

First update  : 84 milliseconds
First text    : 84 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 1011
Output tokens : 51
Tokens used   : 1062
Duration      : 540 milliseconds
```
Now, the model is really adamant that Joey is indeed a black cat. I can't convince it otherwise, it is utterly committed.

A few turns later it is confident that we are talking about two black cats named Joey and Cloe who both have slender legs and look up to themselves. They Love to play with other cats it turns out.

I try once more, and ask it about the duck, hoping to get some kind of memory of our good friend Joey:
```
> Who was the duck?

---
The duck was a black cat, and he loved to chase squirrels and play with other cats. He's a kind and gentle cat who always looks up at Joey and Cloe. They love to make new friends and are very affectionate.
---

First update  : 79 milliseconds
First text    : 79 milliseconds
Thinking time : 0 milliseconds
Finish reason : stop
Input tokens  : 1215
Output tokens : 49
Tokens used   : 1264
Duration      : 461 milliseconds
```
But alas, the duck now is a black cat who loves to chase squirrels. Rest in peace Joey the duck.

Anyway, apart from this short but hilarious convo we can see a few things:

* The number of input tokens doesn't seem to make a real impact when using this model. Time to first text is always well in the 100 ms range (except on cold starts).
* Thinking time is consistently zero, as expected for a non-thinking model.
* Unless explicitly asking for a particular length, both `qwen3.5:4b` and `smollm2:135m` seem to produce responses that are, on average, quite consistent lengthwise. Qwen sits around 800 tokens while Smoll likes to output around 50 tokens.
* Don't expect to have any coherent conversations with Smoll, it will easily go off the rails after a few turns. It's pretty decent for one-offs though.
* I think my prediction was pretty accurate, time to first text doesn't seem to be affected by input tokens that much, it stays relatively stable at around 80 milliseconds. 

## What I learned
We restructured the application a bit, so I learned a little bit how to deal with somewhat involved REPL agent loops. Also learned how to remember the chat history so that we can keep long conversations going. I played around with `qwen3.5:4b` and `smollm2:135m` and got a feel for their capabilities and limitations. By capturing the metrics and doing a bit of analysis I also got feel for how growing input prompts and conversation length affect the quality and performance of the model responses.

Most of the details of what I learned are already captured in different sections of this journal.

### Turn metrics
Below is a some recorded metrics of a somewhat long conversation. This is with a model based on `qwen3.5:4b` doing a random role playing session. I didn't give any extra instructions and the modelfile doesn't have any specific response length instructions.

| Turn | Input | ΔInput  | Output | Total | First update | First text | Note |
|------|-------|----------|--------|-------|--------------|------------|------------|
| 1| 151 | -  | 667 | 818| 13 s| 27 s| Cold start |
| 2| 310| 159  | 680| 990| 13 s| 25 s| Cold start|
| 3 | 580 | 270  | 852| 1432| 596 ms| 15 s| |
| 4 | 941 | 361  | 700 | 1641 | 626 ms| 11 s | | 
| 5| 1317 | 376  | 924 | 2241 | 664 ms | 16 s | |
| 6 | 1779 | 462  | 826 | 2605 | 14 s | 28 s | Cold start|
| 7 | 2195 | 416  | 611 | 2806 | 710 ms | 7 s| |
| 8 | 2610 | 415  | 753 | 3363 | 592 ms | 14 s| |
| 9 | 2951 | 341  | 868  | 3819| 667 ms | 17 s| |
| 10 | 3339 | 388  | 805 | 4144 | 636 ms | 16 s | |
| 11 | 3678 | 339  | 755 | 4433 | 667 ms | 14 s | |
| 12 | 4034 | 356  | 769 | 4803 | 575 ms | 19 s | |


Looking at the numbers above there's a few things:

* As expected the number of input tokens is growing but not by as much as I initially expected.
* It's also interesting to see how the delta between input size tends to stabilize (and even shrink) around turn 7. ~~Maybe this is due to caching?~~ This is due to *old thinking* which Ollama leaves out of the next prompt (investigate this further later).
* There are a few time anomalies due to cold starts. I was taking too long to write down notes and timings so the model got unloaded while the conversation was going on. I added a note column to mark these.
* Time to first update and time to first text seem to be stable. Numbers vary but not significantly enough to draw any meaningful conclusions. I guess we can say that the number of input tokens does not really affect these.

## Next

Step 6: stop an answer without leaving the program.
