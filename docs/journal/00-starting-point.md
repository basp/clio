# Step 0: Starting point

*Started 2026-12-29*

## Goal

Know that the tools work before writing any code. Done when the .NET SDK runs and a local model answers in `ollama run`.

## Versions found today

| Package | Version | Note |
|---|---|---|
| XenoAtom.Terminal.UI | 3.13.0 | Built for .NET 10, usable from .NET 11 |
| OllamaSharp | 5.5.7 | Brings in Microsoft.Extensions.AI 11.1.0 or later |
| Microsoft.Extensions.AI | 11.1.0 | Supports .NET 11 |

## The machines

Clio is developed on the desktop. The laptop was described first, so older notes may assume it.

| Item | Desktop | Laptop |
|---|---|---|
| Processor | Intel Core i5-9600K | Intel Core Ultra 7 255H |
| Memory | 16 GB | 32 GB DDR5 |
| GPU | NVIDIA GeForce RTX 2060 with 6 GB of its own. It can borrow 8 GB of normal memory, but that is much slower | Intel Arc 140T, built into the processor. It has no memory of its own and shares the 32 GB |
| Strength | Speed | Room for larger models and contexts |

| Item | Value |
|---|---|
| .NET SDK | 11.0.101 |
| Ollama version | 0.40.26 |
| Terminal | Windows Terminal 1.25.3551.0|
| Models | Many custom Modelfiles, mostly based on gemma4:e4b and qwen3.5:4b, plus a smollm2 variant for quick tests |

## Ollama settings
### Laptop

* Intel Core Ultra 7 255H
* 32 GB DDR5
* Arc 140T GPU

| Variable | Value | What it does |
|---|---|---|
| `OLLAMA_IGPU_ENABLE` | `1` | Allows the built-in GPU. Without it, Ollama skips Intel integrated graphics |
| `OLLAMA_VULKAN` | `1` | Uses the Vulkan driver for the GPU. Already the default on Windows, so harmless |
| `OLLAMA_CONTEXT_LENGTH` | `8192` | Default context size when neither the Modelfile nor the request sets one |
| `OLLAMA_FLASH_ATTENTION` | `1` | Saves memory. Needed for the next setting |
| `OLLAMA_KV_CACHE_TYPE` | `q8_0` | Stores the context in 8 bits instead of 16, which saves memory. See the experiment below |

### Desktop

* Intel Core i5-9600K CPU @ 3.70GHz
* 16 GB RAM
* NVIDIA GeForce RTX 2060 6GB

| Variable | Value | What it does |
|---|---|---|
| `OLLAMA_CONTEXT_LENGTH` | `8192` | Default context size when neither the Modelfile nor the request sets one |
| `OLLAMA_FLASH_ATTENTION` | `1` | Saves memory. Needed for the next setting |
| `OLLAMA_KV_CACHE_TYPE` | `q8_0` | Stores the context in 8 bits instead of 16, which saves memory. See the experiment below |


**Keep checking** after changing the model or the context size. A larger context takes more memory, and what does not fit moves to the processor, which is much slower.

**Do not rely on `ollama ps` alone.** In version 0.40.26 it can report far too little memory, and "100% GPU" when that is not true. On the desktop it showed 447 MB and 100% GPU for gemma4:e4b, while Task Manager showed that the processor was doing part of the work. A [fix](https://github.com/ollama/ollama/pull/20886) was merged on 26 December 2026, after 0.40.26 came out. Until then, also check:

- the processor and GPU load in Task Manager during an answer
- the memory in use with `nvidia-smi` (desktop)
- the **eval rate** from `ollama run <model> --verbose`

## Experiment: is the 8-bit context worth it?

*Not done yet. Do it before step 7, on each machine.*

Someone measured both settings on the same processor and GPU as the laptop, with a model based on qwen3.5:4b, a 32k context and a prompt of 12,100 tokens (Ollama 0.40.19, one request at a time):

| | 8-bit (`q8_0`) | 16-bit (`f16`, the default) |
|---|---|---|
| Reading the prompt | 150 tokens/s | 332 tokens/s |
| Time before the first word | about 80 seconds | about 35 seconds |
| Memory | 3.5 GiB | 3.9 GiB |

If that holds here, 16-bit is twice as fast at reading for about half a GiB more. It is one person's test on an older version, so measure it:

1. Take a text file of about 15 KB. That is long enough to measure and still fits in 8k.
2. Run `Get-Content .\long.txt -Raw | ollama run <model> --verbose "Summarise this"` and write down **prompt eval rate** and **eval rate**.
3. Quit Ollama, set `OLLAMA_KV_CACHE_TYPE` to `f16`, start Ollama, and repeat step 2 with the same file.
4. Compare. Also look at the GPU memory in Task Manager.

### Desktop

Results using `qwen3.5:4b` with a ~15 KB prompt.

| Aspect| 8-bit | 16-bit |
|---|---|---|
| Prompt eval rate | 1778 tokens/s | 1633 tokens/s |
| Eval rate | 72 tokens/s| 72 tokens/s|
| GPU memory in Task Manager | Claimed on load, stable during run | Claimed on load stable during run |

Source: [measurements](https://github.com/gonicolas12/My_AI/pull/71)

**Tentative conclusion**: The performance impact of changing to `f16` seems to be negligible. The `prompt eval rate` is slightly lower, but the `eval rate` remains the same. The GPU memory usage is also similar in both cases.

### Prompt eval rate
During testing, I observed something interesting. Running a *cold run* (where Ollama still has to layer the model) yields **inflated** `prompt eval rate` results. This was tested using `OLLAMA_KV_CACHE_TYPE=f16` on a file that is roughly 15 KB. 

Running the following command where `$long` points to a roughly 15 KB file:
```
`Get-Content .\long.txt -Raw | ollama run <model> --verbose "Summarise this"`
```
On a **cold** run the reported `prompt eval rate` is **1766.96 tokens/s**. On a warm run, where the model is already layered, the `prompt eval rate` plummets to **11.76 tokens/s**. Two orders of a magnitude down. This behavior was observed using `q8_0` and `f16` cache types.

What is happening here? To be honest, I don't really know, but since the delta can consistently be reproduced with a cold start versus a warm start I suspect something is going on in that phase. My hypothesis is that as part of the "booting up a model" process, there is already a bunch of messages going on between Ollama and the LLM. Maybe these are diluting the final usage metrics. Or maybe the model is debating internally? Also, since I'm constructing the `Usage` instance myself, without specifying any duration, I wonder how these rate metrics are even calculated.

> Subsequent tests confirm the inflated `prompt eval rate` results. Cold starts consistently yield about a 100x inflated rate versus warmed up models.

My conclusion? A *warmup request* (i.e. empty chat prompt) is probably a good idea. We want this anyway so that we can distinguish between warmup and thinking phase. I'm still not sure why we get so inflated results, needs more investigation.

#### Update on eval rate
It's not the warm versus cold start that causes the discrepancy in eval numbers. It's the fact that Ollama caches a lot of the prompt so the `prompt eval rate` during a warm start is actually deflated (due to the caching). In the `--verbose` output we can actually see this, look at the `prompt eval cached` value and there's a big chance it will be very near to the `prompt eval count` value. All those cached values are **not** counted in the `prompt eval rate` so that is why it reports a lower rate during warm runs.

One way to evaluate this is to use a similarly sized but different file. Even changing the first word is ok. If we use that, the numbers should be more reflective of the actual eval rate. Alternating between two very similar files (one is a slightly altered copy of the other) we can see that results are consistent. 

However, there is still a trap here it seems: Ollama is quite aggressive in its caching behavior. If we simply alternate between `$long` and `$long2`, it turns out that Ollama is quite happily caching the `$long2` prompt **alongside** the `$long` prompt. This is great and Ollama is a doing a great job here but, we need to keep this in mind while evaluating the metrics.

### Model persistence
Ollama keeps models in memory for a set amount of time. This is configurable with `OLLAMA_KEEP_ALIVE `. The default is 5 minutes. I think I should keep this in mind during development and testing because it may affect the results. If I already have a model loaded, loading a different model might spill over. 

## Worth knowing before starting

**The context is 8k by default.** This comes from `OLLAMA_CONTEXT_LENGTH`. A Modelfile that sets `num_ctx` overrides it, and so does a request that sets a size. 8k is fine for steps 1 to 12. Tools need more, because every file the model reads takes up room. Ollama's documentation advises at least 64,000 tokens for agents, but 32k is a more realistic start on the laptop. On the desktop even that may not fit, so measure it first. This is why step 7 sets the size and step 8 shows how full it is.

**The models support tools.** The Ollama library lists tool support for gemma4, qwen3.5 and smollm2.

| Model | Context limit | Thinking |
|---|---|---|
| gemma4:e4b | 128K | Yes |
| qwen3.5:4b | Not stated on its page | Yes |
| smollm2 | 8K | No |

These are the most each model can handle. What it actually gets depends on the Modelfile, the request and GPU memory.

**Old thinking should not go back to gemma4.** Its page says to keep only the final answer from earlier turns. OllamaSharp does send thinking back if it is left in the history, so step 8 has to deal with this.

**The screen has one thread.** Terminal.UI objects may only be changed from the thread that runs the app. Text streaming in from a model has to respect that, which is why step 11 is a step of its own.

**Test support shapes the design.** Terminal.UI can run an app in tests without a real terminal, but its documentation says this does not yet cover apps driven by an update callback. Keep this in mind at step 10.

## What happened

The SDK and Ollama are installed, and the models are already in regular use. .NET 11 replaced .NET 10 as the target, because prototypes on it worked well. See decision 1.

## What I learned

Not to rely on `ollama ps` alone. It is worth checking an important number in a second way.

## Next

Step 1: an empty program that prints one styled line.
