# Roadmap

Each step adds one new idea and ends with something you can see working. The program runs at the end of every step.

The steps get less certain further down. Expect to rewrite them as you learn.

## How each step goes

1. **Agree on the goal.** One sentence, plus how to tell it is done.
2. **Understand the idea.** What is new here, and why it works that way.
3. **Build it.** As little as possible.
4. **Try to break it.** Stop Ollama, press Ctrl+C, type nothing.
5. **Write the journal entry.** Then commit the code and the entry together.

## Part 1: Talk to a model

Plain terminal output, no screen layout yet.

| Step | Goal | New idea | Done when |
|---|---|---|---|
| 0 | Check the ground | None | The .NET SDK works, and a model answers in `ollama run` |
| 1 | An empty program | Project setup, first use of the terminal library | It prints one styled line, and the first commit exists |
| 2 | List the installed models | Calling Ollama, async, a clear error message | It lists models, and says so plainly when Ollama is not running |
| 3 | One question, one answer | `IChatClient` | A fixed question gets an answer |
| 4 | Stream the answer | `IAsyncEnumerable` | Words appear as they are generated |
| 5 | A conversation | Message history | The model remembers what you said two turns ago |
| 6 | Stop an answer | Cancellation | You can interrupt an answer and keep chatting |

## Part 2: Make the chat useful

| Step | Goal | New idea | Done when |
|---|---|---|---|
| 7 | Choose model, system prompt and context size | Settings, chat options, picking from a long list | You can change all three without rebuilding, and a custom model keeps its own settings if you change nothing |
| 8 | Show thinking, token counts and speed | Content types other than text | Thinking looks different from the answer, old thinking is not sent back with a new question, and you see how full the context is |

## Part 3: A real screen

| Step | Goal | New idea | Done when |
|---|---|---|---|
| 9 | Separate the conversation from the terminal | A core that does not know about the UI, first tests | Tests run a conversation against a fake model |
| 10 | Build the screen with made-up text | Layout, `DocumentFlow`, `PromptEditor` | You can type, scroll and quit, with no model involved |
| 11 | Connect the two | The UI thread | Answers stream onto the screen while typing still works |
| 12 | Polish | Markdown, spinner, status line | Code blocks look right, and you can tell reading the prompt from writing the answer |

## Part 4: From chat to harness

| Step | Goal | New idea | Done when |
|---|---|---|---|
| 13 | One harmless tool: the current time | The tool loop, written by hand | The model asks for the time, gets it, and uses it |
| 14 | Read-only file tools | Keeping tools inside one folder | It can answer a question about a file, cannot read outside the folder, and a huge file does not fill the context |
| 15 | A tool that writes files | Asking permission | Nothing changes on disk without your yes |
| 16 | Survive mistakes | Limits, passing errors back to the model | A failing tool or an endless loop does not end the session |
| 17 | Survive a full context | Trimming or summarising history | A long session keeps working, and you are told when something is dropped |
| 18 | Save and resume | Storing a session | You can close the program and continue tomorrow |

After step 16 this is a minimal but useful harness. Steps 17 and 18 make it comfortable.

## Parked

Good ideas that are not needed yet. Add to this list instead of to the current step.

- Running shell commands
- MCP servers
- Slash commands and completion
- Syntax highlighting in code blocks
- Other model providers
- Native AOT
