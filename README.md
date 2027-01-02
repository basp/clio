# Clio

Clio is a small terminal application for working with language models that run locally in Ollama. It is built in very small steps, and each step is written down.

#### Status 
* ~~Step 1 - the first program~~ (done)
* ~~Step 2 - list models~~ (done)
* ~~Step 3 - one question~~ (done)
* ~~Step 4 - stream the answer~~ (done)
* ~~Step 5 - chat with a local model~~ (done)
* ~~Step 6 - stop an answer with Ctrl+C~~ (done)
* Step 7 - choose the model, system prompt and context size (in progress)

## What it should do

- Chat with a local model, with the answer appearing as it is generated.
- Let the model use a few tools, such as reading files, inside one working folder.
- Ask for permission before a tool changes anything.
- Stay small enough that one person can read all of the code.

## What it leaves out for now

Cloud models, several agents at once, plugins, MCP servers, and running shell commands. These may come later. See "Parked" in the roadmap.

## Built with

| Part | Library |
|---|---|
| Terminal UI | XenoAtom.Terminal.UI |
| Connection to Ollama | OllamaSharp |
| Chat and tool types | Microsoft.Extensions.AI |

## Documentation

- [Roadmap](docs/roadmap.md): the steps, in order, and how to tell when each is done
- [Decisions](docs/decisions.md): choices made, why, and what would change them
- [Journal](docs/journal/): one entry per step
