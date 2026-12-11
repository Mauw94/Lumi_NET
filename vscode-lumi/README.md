# Lumi for VS Code

Syntax highlighting, snippets and completion for Lumi (`.lumi` files).

## What you get

- **Highlighting** from a TextMate grammar (`syntaxes/lumi.tmLanguage.json`): keywords, `let`/`var`/`const`,
  `fn` and `struct` declarations with their names and parameters, `new Type(...)`, strings with escapes,
  numbers (decimal, `0x`, `0b`, `0o`), `//` and `/* */` comments, operators including `->`, the prelude
  globals `File`, `Map`, `Set`, `Math` and their methods, and method calls such as `grid.length()`.
  Words after a dot are always members, so `m.set(...)` and `x.get(...)` don't light up as keywords.
- **Editing**: `Ctrl+/` toggles `//` comments, `Shift+Alt+A` toggles block comments, brackets and quotes
  auto-close, and indentation follows `{ }`.
- **Snippets**: `fn`, `struct`, `if`, `ifelse`, `elseif`, `for` (range), `forstep`, `fori`, `forin`,
  `forgrid`, `while`, `let`, `var`, `print`, `readlines`, `map`, `set`, `count`, `dirs` and `aoc`
  (a starter for an Advent of Code day).
- **Completion**: keywords, types, prelude globals and the names declared in the current file; after
  `File.` / `Map.` / `Set.` / `Math.` their methods with signatures; after any other `x.` the list, string,
  map, set and tuple methods plus fields and methods used elsewhere in the file. Lumi is dynamically typed
  and there is no language server yet, so member completion doesn't know the type of `x`.

The keyword and method lists come from `Lumi.Language/KeywordCatalog.cs` and
`Lumi.StdLib/StandardLibraryRegistry.cs`. When the language or stdlib grows, update
`syntaxes/lumi.tmLanguage.json` and the lists at the top of `extension.js` to match.

## Install it locally

No build step and no `npm install`: the extension is plain JSON and JavaScript.

### Option 1: link the folder (best while you're still changing it)

Windows (Command Prompt, no admin needed for a junction):

```bat
mklink /J "%USERPROFILE%\.vscode\extensions\lumi.vscode-lumi-0.1.0" "C:\git\Lumi_NET\vscode-lumi"
```

PowerShell:

```powershell
New-Item -ItemType Junction -Path "$env:USERPROFILE\.vscode\extensions\lumi.vscode-lumi-0.1.0" -Target "C:\git\Lumi_NET\vscode-lumi"
```

macOS / Linux:

```sh
ln -s "$PWD/vscode-lumi" ~/.vscode/extensions/lumi.vscode-lumi-0.1.0
```

Then run **Developer: Reload Window** in VS Code (`Ctrl+Shift+P`). After editing the grammar or
`extension.js`, reload the window again to pick up the changes.

### Option 2: package a .vsix

```sh
cd vscode-lumi
npx @vscode/vsce package   # answer "y" if it asks about a missing LICENSE
code --install-extension vscode-lumi-0.1.0.vsix
```

(Or in VS Code: Extensions view, `...` menu, **Install from VSIX...**.)

### Option 3: try it without installing

Open the `vscode-lumi` folder in VS Code, press `F5` and pick **VS Code Extension Development** if it
asks for a debugger. A second VS Code window opens with the extension loaded; open any `.lumi` file there.

## Checking the colors

Put the cursor on any token and run **Developer: Inspect Editor Tokens and Scopes** to see which
grammar scope it got. Colors come from your theme, so a scope only shows up in its own color when
the theme styles it.

## Later: a language server

A next step would be a small C# language server that reuses Lumi's lexer, parser and semantic analyzer
for real errors as you type, go to definition, and completion that knows the type of `x` in `x.`.
