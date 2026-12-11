// Completion for Lumi (.lumi) files.
// No language server: the lists below mirror Lumi.Language/KeywordCatalog.cs and
// Lumi.StdLib/StandardLibraryRegistry.cs, so update them together when the stdlib grows.
const vscode = require('vscode');

const KEYWORDS = [
  'let', 'var', 'const', 'fn', 'return', 'struct', 'new', 'this',
  'if', 'else', 'for', 'in', 'to', 'step', 'while', 'break', 'continue', 'print',
  'true', 'false', 'null', 'undefined'
];

const TYPES = ['int', 'str', 'bool', 'list', 'double', 'float', 'long', 'char', 'byte', 'short'];

// Prelude globals: available everywhere without an import.
const PRELUDE = {
  File: {
    doc: 'File system helpers.',
    methods: {
      readText: ['(path: str) -> str', 'Read a whole file as one string.'],
      readLines: ['(path: str) -> list', 'Read a file as a list of lines.'],
      writeText: ['(path: str, text: str)', 'Write text to a file, replacing it.'],
      appendText: ['(path: str, text: str)', 'Append text to a file.'],
      writeLines: ['(path: str, lines: list)', 'Write a list of lines to a file.'],
      create: ['(path: str)', 'Create an empty file.'],
      delete: ['(path: str)', 'Delete a file.']
    }
  },
  Map: {
    doc: 'Maps (insertion-ordered dictionaries).',
    methods: { create: ['() -> map', 'Create an empty map.'] }
  },
  Set: {
    doc: 'Sets (insertion-ordered, values compared like map keys).',
    methods: {
      create: ['() -> set', 'Create an empty set.'],
      from: ['(items) -> set', 'Create a set from a list, string, tuple, map (its keys) or set.']
    }
  },
  Math: {
    doc: 'Math helpers.',
    methods: {
      abs: ['(x) -> number', 'Absolute value.'],
      min: ['(a, b) -> number', 'The smaller of two numbers.'],
      max: ['(a, b) -> number', 'The larger of two numbers.'],
      floor: ['(x) -> number', 'Round down.'],
      ceil: ['(x) -> number', 'Round up.'],
      sqrt: ['(x) -> number', 'Square root.'],
      pow: ['(x, y) -> number', 'x to the power y.']
    }
  }
};

// Methods on values. Lumi is dynamically typed, so after `x.` we offer all of them,
// with the types that have each method in the detail.
const VALUE_METHODS = {
  list: {
    add: '(item) -> list', remove: '(item) -> bool', removeAt: '(index: int)', length: '() -> int',
    contains: '(item) -> bool', indexOf: '(item) -> int', sort: '() -> list (in place)',
    reverse: '() -> list (in place)', join: '(separator: str) -> str', sum: '() -> number',
    min: '() -> item', max: '() -> item'
  },
  str: {
    length: '() -> int', toInt: '() -> number', trim: '() -> str', split: '(separator: str) -> list',
    chars: '() -> list', indexOf: '(text: str) -> int', contains: '(text: str) -> bool',
    substring: '(start: int, end: int) -> str', startsWith: '(text: str) -> bool',
    endsWith: '(text: str) -> bool', replace: '(old: str, new: str) -> str'
  },
  map: {
    get: '(key) -> value', getOr: '(key, fallback) -> value', set: '(key, value) -> map',
    has: '(key) -> bool', remove: '(key) -> bool', keys: '() -> list', values: '() -> list',
    length: '() -> int'
  },
  set: {
    add: '(item) -> set', has: '(item) -> bool', contains: '(item) -> bool', remove: '(item) -> bool',
    length: '() -> int', values: '() -> list'
  },
  tuple: { length: '() -> int' }
};

function methodItem(name, detail, doc, kind) {
  const item = new vscode.CompletionItem(name, kind);
  item.detail = detail;
  if (doc) item.documentation = new vscode.MarkdownString(doc);
  const noArgs = detail.startsWith('()');
  item.insertText = new vscode.SnippetString(noArgs ? `${name}()` : `${name}($0)`);
  if (!noArgs) item.command = { command: 'editor.action.triggerParameterHints', title: '' };
  return item;
}

function valueMethodItems() {
  const byName = new Map();
  for (const [type, methods] of Object.entries(VALUE_METHODS)) {
    for (const [name, sig] of Object.entries(methods)) {
      if (!byName.has(name)) byName.set(name, []);
      byName.get(name).push(`${type}: ${sig}`);
    }
  }
  return [...byName.entries()].map(([name, sigs]) => {
    const firstSig = sigs[0].slice(sigs[0].indexOf(':') + 2);
    const item = methodItem(name, firstSig, sigs.map(s => '`' + s + '`').join('  \n'),
      vscode.CompletionItemKind.Method);
    item.detail = sigs.map(s => s.split(':')[0]).join(', ');
    return item;
  });
}

// Names declared in the current file: variables, functions, structs, parameters, loop variables,
// struct fields and methods.
function documentSymbols(rawText) {
  const text = stripCommentsAndStrings(rawText);
  const found = new Map();
  const add = (name, kind) => { if (!found.has(name)) found.set(name, kind); };
  const K = vscode.CompletionItemKind;
  const id = '[A-Za-z_$][A-Za-z0-9_]*';
  let m;
  const decl = new RegExp(`\\b(let|var|const)\\s+(${id})`, 'g');
  while ((m = decl.exec(text))) add(m[2], m[1] === 'const' ? K.Constant : K.Variable);
  const fn = new RegExp(`\\bfn\\s+(${id})\\s*\\(([^)]*)\\)`, 'g');
  while ((m = fn.exec(text))) {
    add(m[1], K.Function);
    for (const p of m[2].split(',')) {
      const name = p.split(':')[0].trim();
      if (/^[A-Za-z_$][A-Za-z0-9_]*$/.test(name)) add(name, K.Variable);
    }
  }
  const struct = new RegExp(`\\bstruct\\s+(${id})`, 'g');
  while ((m = struct.exec(text))) add(m[1], K.Struct);
  const forVar = new RegExp(`\\bfor\\s+(${id})\\s+in\\b`, 'g');
  while ((m = forVar.exec(text))) add(m[1], K.Variable);
  return found;
}

// Blank out comments and strings so the regexes below only see code.
function stripCommentsAndStrings(text) {
  return text.replace(/\/\*[\s\S]*?\*\/|\/\/[^\n]*|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*'/g,
    m => m.replace(/[^\n]/g, ' '));
}

function memberNames(rawText) {
  // Struct fields (`name: type;`) and anything used after a dot, so struct members show up too.
  const text = stripCommentsAndStrings(rawText);
  const names = new Set();
  let m;
  const field = /^\s*([A-Za-z_$][A-Za-z0-9_]*)\s*:\s*[A-Za-z_$][A-Za-z0-9_<>]*\s*(->[^;]*)?;/gm;
  while ((m = field.exec(text))) names.add(m[1]);
  const dotted = /[A-Za-z0-9_)\]](?<!\b(?:File|Map|Set|Math))\s*\.\s*([A-Za-z_$][A-Za-z0-9_]*)/g;
  while ((m = dotted.exec(text))) if (!KEYWORDS.includes(m[1])) names.add(m[1]);
  return names;
}

function activate(context) {
  const selector = { language: 'lumi' };

  const provider = vscode.languages.registerCompletionItemProvider(selector, {
    provideCompletionItems(document, position) {
      const linePrefix = document.lineAt(position).text.slice(0, position.character);

      // Don't complete inside comments or strings (cheap check on the current line).
      const beforeCursor = linePrefix.replace(/"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, '""');
      if (beforeCursor.includes('//') || /["']/.test(beforeCursor.replace(/""/g, ''))) return [];

      // `File.`, `Math.` ...
      const prelude = linePrefix.match(/\b(File|Map|Set|Math)\s*\.\s*[A-Za-z0-9_]*$/);
      if (prelude) {
        const { methods } = PRELUDE[prelude[1]];
        return Object.entries(methods).map(([name, [sig, doc]]) =>
          methodItem(name, sig, doc, vscode.CompletionItemKind.Function));
      }

      // `value.`: stdlib methods plus members seen in this file.
      if (/\.\s*[A-Za-z0-9_]*$/.test(linePrefix) && !/\d\.\d*$/.test(linePrefix)) {
        const items = valueMethodItems();
        const known = new Set(items.map(i => i.label));
        for (const name of memberNames(document.getText())) {
          if (known.has(name)) continue;
          const item = new vscode.CompletionItem(name, vscode.CompletionItemKind.Field);
          item.sortText = '0' + name; // members from this file first
          items.push(item);
        }
        return items;
      }

      const items = [];
      for (const kw of KEYWORDS) {
        items.push(new vscode.CompletionItem(kw, vscode.CompletionItemKind.Keyword));
      }
      for (const t of TYPES) {
        items.push(new vscode.CompletionItem(t, vscode.CompletionItemKind.TypeParameter));
      }
      for (const [name, { doc }] of Object.entries(PRELUDE)) {
        const item = new vscode.CompletionItem(name, vscode.CompletionItemKind.Module);
        item.detail = 'Lumi prelude';
        item.documentation = doc;
        items.push(item);
      }
      for (const [name, kind] of documentSymbols(document.getText())) {
        const item = new vscode.CompletionItem(name, kind);
        item.sortText = '0' + name; // local names before keywords
        items.push(item);
      }
      return items;
    }
  }, '.');

  context.subscriptions.push(provider);
}

function deactivate() {}

module.exports = { activate, deactivate };
