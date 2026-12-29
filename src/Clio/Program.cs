using XenoAtom.Terminal;

// Works - of course, textbook example.
Terminal.WriteMarkupLine("[yellow]Hello[/][bold],[/] [cyan]world[/][bold]![/]");

// `[0]` is interpreted as a color (black) so output appears empty.
Terminal.WriteMarkupLine("items[0].Name");

// Works as expected, markup output as plain text.
Terminal.WriteLine("items[0].Name");

// Properly marked up message.
var message = "[bold]";
Terminal.WriteMarkupLine($"[red]{message}[/]");

// Hah, this indeed fails, certainly counterintuitive.
var s = $"[red]{message}[/]";
Terminal.WriteMarkupLine(s);

// This works fine (no markup of course).
Terminal.WriteLine($"{message}");