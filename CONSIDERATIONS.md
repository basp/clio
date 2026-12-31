# Clio: considerations after Step 5

Clio looks ready to move from conversation history to cancellation. The
[Step 5 journal](docs/journal/05-a-conversation.md) records successful recall
across turns and a prompt loop that survives a dropped connection. The main
question for Step 6 is **what should the model remember when the user stops an
answer halfway through?**

This review is based on the source, project configuration and documented
experiments. The application was not run independently. These suggestions
leave the [roadmap](docs/roadmap.md) and [decisions](docs/decisions.md) open
for revision as more evidence comes in.

## What to keep

The README sets a useful constraint: “Stay small enough that one person can
read all of the code.” At Step 5, a reader can follow an entire conversation
in [Program.cs](src/Clio/Program.cs). `LoopAsync` owns the history,
`OneTurnAsync` streams a response, and `TurnResult` carries the completed
response and timings back to the loop. Keep that structure while it remains
easy to follow.

- Keep conversation code behind `IChatClient`. It leaves room for a fake
  model in tests and keeps Ollama-specific details near the client setup.
- Write the first tool loop by hand. That gives Clio explicit control over
  what enters history, when to ask for permission and when to stop.
- Preserve a custom model's defaults unless the user explicitly overrides
  them. Check tool behaviour on two model families before drawing conclusions
  about the harness.
- Keep recording predictions, experiments and surprises in the journal.
  The distinction between the first update and the first visible answer is
  already a useful finding from that process.

## Step 5: finish the journal

The journal's completion checklist is checked off. Fill in “What I learned,”
revise the explanation of context growth below and update the README status.
The longer conversation where Qwen lost track of the story is worth keeping
as an open question for Step 8.

### How history grows

When each exchange adds roughly the same number of tokens, the input to each
request grows **linearly**. The cumulative input submitted across all requests
grows **quadratically** if Clio keeps sending the full history.

For example, assume the first request contains 200 tokens and each subsequent
request adds another 200:

| Turn | Input tokens for this request | Total input tokens submitted so far |
|---:|---:|---:|
| 1 | 200 | 200 |
| 2 | 400 | 600 |
| 3 | 600 | 1,200 |
| 10 | 2,000 | 11,000 |
| 20 | 4,000 | 42,000 |
| 40 | 8,000 | 164,000 |

The current request matters for context capacity. The cumulative total
describes how much input Clio has submitted. Ollama may reuse a cached
prefix, so that total alone cannot tell us how much work the model repeated.
Large tool results will also make individual turns less predictable.

## Step 6: decide what survives interruption

Clio adds the user message before starting generation. It adds the assistant
messages only after `OneTurnAsync` returns successfully. If the stream throws
after printing some text, the user can see an answer that is missing from
the next request.

Consider this exchange:

```text
User: Explain how a compiler works.
Assistant: The first stage is lexical analysis...
[Cancelled]
User: Elaborate on that first stage.
```

The follow-up depends on the interrupted answer. A suggested policy:

| Outcome | What to keep and show |
|---|---|
| Connection fails before an answer | Keep the question, as proposed in the journal. Make it clear how to retry. |
| Stream fails after text appears | Mark the answer as incomplete and tell the user whether the partial text will be sent again. |
| User stops generation | Keep any visible answer text in history, mark the interruption in the terminal and return to the prompt. |
| Generation completes | Append the completed response once. |

If cancellation happens before any answer text appears, avoid creating an
empty assistant message. Keep the cancellation token specific to the turn
so the next prompt can still run. Check Ctrl+C separately while typing,
while waiting for the first update and while text is streaming.

### Consider a few tests before Step 9

A small fake `IChatClient` could yield known updates, throw after the first
chunk or wait for cancellation. Inspect the messages it receives on the
**next** request. That verifies what the model will see even when terminal
output looks correct.

Start with successful completion, failure before the first update and
cancellation after visible text. Add a broken stream, an empty response and
a reasoning-only response as needed. Keep the broader separation of terminal
and conversation code scheduled for Step 9.

## Step 8: investigate what the model receives

When Qwen lost track of the story, `/history` showed the expected text in
the expected order. That narrows the investigation. It doesn't establish
that the context window was exceeded.

Follow one reproducible conversation through these stages:

1. Inspect the roles and content types in Clio's `ChatMessage` list.
   `/history` currently prints `message.Text`, which omits other content
   such as reasoning.
2. Check what OllamaSharp actually sends, particularly for old reasoning.
3. Check how the model's chat template renders the messages.
4. Compare the prompt token count with the active context size and look for
   evidence of truncation.
5. Repeat a simple recall question at increasing history lengths. A model
   can lose track of a fact even when it is present in the prompt.

Use a short, fixed story with a distinctive fact near the beginning. Keep
the final question the same and vary the amount of intervening text. This
helps separate the effect of a longer history from a harder question.

### Interpret timing measurements carefully

Clio currently labels the interval between the first update and the first
non-whitespace answer text as “Thinking time.” The first update could be
metadata, an empty chunk, reasoning or answer text. Label that interval
“First update to first text” until there is a direct measure of reasoning.

| Measurement | What it helps explain |
|---|---|
| Time to first update | How soon the client sees any activity |
| Time to first reasoning content, if present | When the first reasoning chunk arrives |
| Time to first answer text | How long the user waits for an answer to begin |
| Prompt evaluation count and duration | How much input Ollama reports evaluating and how long it took |
| Generated tokens per second | Generation throughput |
| Total duration | How long the user waits for the turn to finish |

Check which native Ollama statistics are available through the client.
Compare repeated runs with a stable prompt prefix against runs where earlier
messages change. In particular, measure the effect of dropping old reasoning
on both context use and prompt evaluation time, as proposed in decision 8.

## Later roadmap decisions

**Step 10: revisit full screen.** Inline output preserves terminal scrollback
and familiar text selection. Try the proposed screen with sample content and
compare everyday tasks: copying a code block, reviewing an earlier answer,
choosing a model and approving a file change. Let those tasks guide the choice.

**Step 13: put limits on the first tool loop.** Set a maximum number of tool
calls per turn, bound result sizes, honour cancellation and handle invalid
arguments. A model that repeatedly requests the same tool should always
return control to the user. Step 16 can then focus on recovery.

**Keep infrastructure small.** A dependency injection container, plugin
system, event bus, extra providers and an agent database can wait for a
concrete use case. If editable instructions become useful, try a text file
first. Revisit the design when repeated work or a specific limitation makes
the cost clear.

Clio's strongest direction is a local assistant whose behaviour the user can
inspect. History, token counts, timings and explicit file permissions all help
answer practical questions: what did the model see, why did it take that long,
and what is it allowed to change?
