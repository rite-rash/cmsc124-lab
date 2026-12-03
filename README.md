# SoundWave (Working title)

## Creators

- Mikaela Kristen C. De Guzman (rgbsod)
- Trisha Mae A. Hechenagocia (rite-rash)

## Overview

SoundWave is a music-themed scripting language. Its syntax borrowed terms from music production. How ths works is that a track declares a value, stream outputs it, and an album will group related tracks into a function. The intended flow is for the input to be a number that doubles as a MIDI note number (0-127), so that arithmetic on a track behaves like transposition and for stream to output the result as a note name.

For the sake of familiarity, this documentation will use **C# keywords** rather than the language's keywords.

The language is built around MIDI. Numbers are **integers only**, so that every number is a valid candidate for a MIDI note number (0-127). Arithmetic on a number behaves like transposition, and native functions such as `note`, `midi`, `transpose` and `octave` convert between note names and MIDI numbers.

## Host language and build

- Host language: C# (.NET 8)
- Version metadata: `cmsc124-lab.csproj` (`TargetFramework net8.0`)
- Build: `./build.sh`
- Requires the .NET 8 SDK, which `./build.sh` restores and builds
  from a clean checkout with no other setup.

## Running it
| Command | What it does |
|---|---|
| `./run <file>` | [Executes a program. Available from Lab 4.] |
| `./run --tokenize <file>` | [Prints the token stream.] |
| `./run --parse <file>` | [Prints the parsed tree.] |
| `./run --eval <file>` | [Evaluates each expression and prints its value.] |
| `./run` | [Starts the REPL.] |

Exit code 0 means the program ran with no errors. See [Errors and diagnostics](#errors-and-diagnostics) for other exit codes.

## File extension

`.play` — must match the `ext` field in every `tests/lab*/manifest.json`.

## Lexical structure

### Keywords

| Keyword | Purpose | Status |
|---|---|---|
| `track` | variable declaration | implemented |
| `stream` | output statement | implemented |
| `album` | function definition | implemented  |
| `repeat` | loop | implemented |
| `live` | boolean true | implemented |
| `mute` | boolean false | implemented |
| `rest` | nil | implemented |
| `chord` | logical and | implemented |
| `solo` | logical or | implemented |


### Operators

| Operator | Meaning |
|---|---|
| `+` | addition / string concatenation |
| `-` | subtraction |
| `*` | multiplication |
| `/` | division |
| `=` | assignment |
| `==` | equality |
| `!=` | not-equal |
| `!` | logical not |
| `<` `<=` `>` `>=` | comparison |



### Literals

| Kind | Syntax | Produces |
|---|---|---|
| number | `4`, `60` | an `int` (token type `BEAT`) |
| string | `"hello"` (no escape sequences) | a `string` (token type `LYRIC`) |
| boolean | `live`, `mute` | a `bool` |
| nil | `rest` | `null` |
| array | `["D5", 64, rest]` | a `List<object?>` |

Decimal literals such as `3.14` are not supported. The scanner reports a static error (exit code 65) with a suggestion:

```
[line 1] Error: Decimals are not supported in SoundWave. Did you mean 314 or 3?
```


### Identifiers

- Start characters: letters (`a`-`z`, `A`-`Z`) or underscore (`_`)
- Continue characters: letters, digits, or underscore
- Case-sensitive: yes
- No length limit is enforced.

### Comments

- Line comments: `//`, running to the end of the line. Discarded by the scanner.
- Block comments: not supported.
- The `comment_prefix` in `tests/lab*/manifest.json` is set to `//`.


## Whitespace and termination

- Whitespace significant: No. Spaces, tabs, and carriage returns are
  discarded after being consumed.
- Statement terminator: semicolon (`;`). Every declaration and statement ends with one.
- Block delimiters: `{` and `}` open and close a block, which creates a new scope.
- Grouping delimiters: `(` and `)` group an expression.

## Token output format

```
Token(type=LYRIC, lexeme="Alice", literal=Alice, line=1)
```

`type` is the token category (keyword, operator, literal, or `LABEL` for an
identifier), `lexeme` is the raw text as it appeared in the source,
`literal` is the converted runtime value for number/string tokens and
`null` for everything else, and `line` is the 1-indexed source line, used
for error messages. Frozen as of Lab 1; changes are recorded in the
changelog.

## Grammar

```
program     → declaration* EOF ;
declaration → albumDecl | varDecl | statement ;
albumDecl   → "album" IDENTIFIER "(" parameters? ")" block ;
parameters  → IDENTIFIER ( "," IDENTIFIER )* ;
varDecl     → "track" IDENTIFIER ( "=" expression )? ";" ;

statement   → exprStmt | forStmt | ifStmt | printStmt
            | releaseStmt | whileStmt | block ;
exprStmt    → expression ";" ;
forStmt     → "for" "(" ( varDecl | exprStmt | ";" )
              expression? ";" expression? ")" statement ;
ifStmt      → "if" "(" expression ")" statement ( "else" statement )? ;
printStmt   → "stream" expression ";" ;
releaseStmt → "release" expression? ";" ;
whileStmt   → "while" "(" expression ")" statement ;
block       → "{" declaration* "}" ;

expression  → assignment ;
assignment  → IDENTIFIER "=" assignment | logic_or ;
logic_or    → logic_and ( "solo" logic_and )* ;
logic_and   → equality ( "chord" equality )* ;
equality    → comparison ( ( "!=" | "==" ) comparison )* ;
comparison  → term ( ( ">" | ">=" | "<" | "<=" ) term )* ;
term        → factor ( ( "-" | "+" ) factor )* ;
factor      → unary ( ( "/" | "*" ) unary )* ;
unary       → ( "!" | "-" ) unary | call ;
call        → primary ( "(" arguments? ")" )* ;
arguments   → expression ( "," expression )* ;
primary     → NUMBER | STRING | "live" | "mute" | "rest" | IDENTIFIER
            | "(" expression ")" | "[" arguments? "]" ;
```

## Parse output format
``` (+ 2.0 (* 3.0 4.0)) ```

- Groupings print as: `group( ...) `
- Numbers print as: ```1.0, 3.0```


## Semantics

- **Paradigm:** SoundWave is an **imperative** language that executes **sequential** statements and supports side-effect (`stream`) output operations
- **Mutability:** bindings are mutable. Variables created with `track` are updated with `=`.
- **Binding time:** the name-to-storage binding is made at runtime, when the `track` statement executes. Redeclaration in the same scope is checked earlier, at parse time.
- **Storage lifetime:** stack-dynamic. Variables defined in a block or album body are erased when it ends.
- **Output:** the `stream` statement.

- **Album scope:** each call to an album runs in its own environment, which holds its parameters and any `track` declared in its body. A name that is not found there is looked up in the global scope. Local variables disappear when the call returns.


### Values and types

A runtime value is one of five kinds, stored in the host language as a single `object`:

| SoundWave value | Host representation |
|---|---|
| number | `int` |
| string | `string` |
| boolean (`live`, `mute`) | `bool` |
| nil (`rest`) | `null` |
| array (`[...]`) | `List<object?>` |

Arrays can be created and passed to native functions such as `playSequence`. Element access and element assignment (`a[0]`, `a[0] = 1`) are not supported, since pointers and indexing are outside the scope of the course.

### Value printing

- **Numbers** always print with a decimal point: `2 + 3` prints `5.0`, and
  `7 / 2` prints `3.5`. 
- **Nil** prints as `rest`.
- **Booleans** print as `live` and `mute`.
- **Strings** print without quotes: `"hi" + " there"` prints `hi there`.
- **Arrays** print in square brackets with comma-separated elements like `[C4, 64, rest])`

### Truthiness

`mute` and `rest` are the only falsey values, following the rule Lox uses. Every other value is truthy, including `0` and the empty string.

### Operator semantics

- **Arithmetic** (`-`, `*`, `/`) works on numbers only.
- **Division** is integer division: `7 / 2` evaluates to `3`. Division by zero is a runtime error (exit code 70).
- **`+`** adds two numbers, or concatenates when either operand is a string. A number mixed with a string is converted to a string.
- **Mixed types** with any other operator are a runtime error (exit code 70).
- **Comparison** (`<`, `<=`, `>`, `>=`) works on numbers only.
- **Equality** (`==`, `!=`) works across types.

### Scope and bindings

- Redeclaration in the same scope: error, exit code 65.
- An uninitialized variable holds `rest`.
- Shadowing is allowed in nested scopes. In `track x = x + 5;` inside a block, the right-hand `x` refers to the outer `x`.
- Undefined name: runtime error, exit code 70.

### Control flow and functions

- `if` / `else`: the dangling `else` binds to the nearest `if`.
- `while` and C-style `for` loops are supported. The `for` initializer is a `track` declaration, an expression, or empty.
- Logical operators return the operand that decided the result, not necessarily a boolean:
  - `solo` returns the left operand if it is truthy, otherwise the right.
  - `chord` returns the left operand if it is falsey, otherwise the right.
- Albums are declared with `album` and return a value with `release`.
- An album with no `release` returns `rest`.
- Calling an album with the wrong number of arguments is a runtime error (exit code 70), for example: `Expected at least 2 arguments but got 1.`

#### Example Code

```
album add(a, b) {
    release a + b;
}
stream(add(3, 4));    // 7
```

## Native functions

| Name | Arguments | Returns | Notes |
| :--- | :--- | :--- | :--- |
| `playNote` | `(noteOrMidi, ms)` where `noteOrMidi` is a string (e.g. `"C4"`), MIDI number (`0-127`), or `rest` (`null`), and duration is a non-negative `int` in milliseconds (or beat constants like `quarter`, `eighth`) | `rest` | Plays a single note scaled by the current tempo (`bpm`) or pauses (`rest`) for the given duration; throws `NativeError` on invalid types or negative duration. |
| `playSequence` | `(notesArray, ms [, mode])` where `notesArray` is an array of note strings, MIDI ints (`0-127`), or `rest`, `ms` is a non-negative `int`, and optional `mode` is `"note"` or `"midi"` | `rest` | Plays each note or pauses on `rest`, scaled by the current `bpm`. If `"note"` or `"midi"` is passed as a third argument, prints each note/MIDI value as it plays; throws `NativeError` on invalid types, mode, or negative duration. |
| `bpm` | `(tempo)` where `tempo` is a positive `int` (beats per minute) | `rest` | Sets the global playback tempo multiplier (`120.0 / tempo`), defaulting to `120` BPM (`1.0x`); throws `NativeError` if `tempo <= 0` or non-integer. |
| `note` | `(midi)` where `midi` is an `int` (`0-127`) | `string` | Converts a MIDI number to its scientific pitch name (e.g. `60` → `"C4"`); throws `NativeError` on non-integer or out-of-range values. |
| `midi` | `(noteName)` where `noteName` is a note `string` (e.g. `"C4"`, `"F#5"`, `"Bb3"`) | `int` | Converts a note string to its MIDI number (`0-127`); throws `NativeError` on invalid note format or out-of-range pitch. |
| `transpose` | `(noteOrMidi, semitones)` where `noteOrMidi` is a note `string` or MIDI `int`, and `semitones` is an `int` | `string` or `int` | Shifts a pitch up or down by `semitones`, returning a note string if given a string or a MIDI int if given an int; throws `NativeError` on `rest` or out-of-range result. |
| `octave` | `(noteOrMidiOrRest, shift)` where the first argument is a note `string`, MIDI `int`, or `rest`, and `shift` is an `int` | `string`, `int`, or `rest` | Shifts a pitch by `shift * 12` semitones (preserving `rest` as `rest` and matching the input type); throws `NativeError` if the shifted MIDI value falls outside `0-127`. |

`stream` is a plain print statement. It does not convert, as helpers `note()` and `midi()`

### Built-in constants (Duration)

Pre-defined integer millisecond values calibrated to the default **120 BPM** tempo (where 1 quarter note = `500` ms) and automatically scaled when `bpm(tempo)` is called:

| Constant | Value (`ms`) | Musical Subdivision (at 120 BPM) |
| :--- | :---: | :--- |
| `whole` | `2000` | 4 beats (whole note) |
| `half` | `1000` | 2 beats (half note) |
| `quarter` | `500` | 1 beat (quarter note) |
| `eighth` | `250` | ½ beat (eighth note) |
| `sixteenth` | `125` | ¼ beat (sixteenth note) |

#### Example usage
```soundwave
bpm(60);
playSequence(["C4", "C4", "G4", "G4", "A4", "A4", "G4"], quarter, "midi");

bpm(240);
playSequence(["E4", "E4", "E4", "E4", "E4", "E4", "E4", "G4", "C4", "D4", "E4", "F4", "F4", "F4", "F4", "F4", "E4", "E4", "E4", "E4"], quarter);
```


## Errors and diagnostics

Message format:

```
[line 1] Error at 'live': Expect expression.
```

| Failure | Exit code |
|---|---|
| usage / command error | 64 |
| lexical or syntax error (including decimals and redeclaration) | 65 |
| no input | 66 |
| runtime error (including division by zero, arity mismatch, `NativeError`) | 70 |


## Testing conventions


| Folder | Activity | Mode | Flag |
|---|---|---|---|
| tests/lab1 | Scanner | sidecar | `--tokenize` |
| tests/lab2 | Parser | sidecar | `--parse` |
| tests/lab3 | Evaluator | sidecar | `--eval` |
| tests/lab4 | Context | inline | none |
| tests/lab5 | Functions | inline | none |

Run locally with:

```
curl -sSL https://raw.githubusercontent.com/WhiteLicorice/cmsc-124-harness/v1.1/run_tests.py -o run_tests.py
./build.sh
python3 run_tests.py tests/lab1
python3 run_tests.py tests/lab2
python3 run_tests.py tests/lab3
python3 run_tests.py tests/lab4
python3 run_tests.py tests/lab5
```

## Sample code

```
track greeting = "hello";
stream greeting;
```

Output:

```
Token(type=TRACK, lexeme=track, literal=null, line=1)
Token(type=LABEL, lexeme=greeting, literal=null, line=1)
Token(type=EQUAL, lexeme==, literal=null, line=1)
Token(type=LYRIC, lexeme="hello", literal=hello, line=1)
Token(type=STREAM, lexeme=stream, literal=null, line=2)
Token(type=LABEL, lexeme=greeting, literal=null, line=2)
Token(type=EOF, lexeme=, literal=null, line=2)
```

### Example program: `examples/scope-demo.play`
```
track total = 0;
track x = 10;

{
    track x = x + 5;
    total = total + x;
    stream total;              // 15.0
}

{
    track y = x / 10;
    total = total + x + y;
    stream total;              // 26.0
}

stream x;                  // 10.0
stream total;                  // 26.0
```

## Design rationale

We chose music production as our theme because we found it interesting. To adhere to the theme, we moved away from generic keywords like `var`, `print` and `fun`: variables became `track`, output became `stream`, functions became `album`, and `return` became `release`.

The core design idea is that numbers double as MIDI note numbers. MIDI notes are whole numbers from 0 to 127, and there is no note 60.5. A numeric type that is meant to be transposed, such as `note(60) + 7`, should therefore be an integer. Allowing decimals would mean every operation could produce a value that is not a valid note, so the scanner rejects decimal literals at compile time with a helpful message, and `/` is integer division. `note`, `midi`, `transpose` and `octave` then work on a clean 0-127 domain and report anything outside it as a `NativeError`.

For the scanner, we limited string handling to simple double-quoted literals without escape sequences, and comments to single-line only. Both
were for the purpose of simplification and to focus more on the logic.

## Known limitations

- Escape sequences inside strings are not supported.
- No length limit for identifiers is enforced.
- Multi-line comments are not supported.
- Decimal numbers are not supported.
- Arrays cannot be indexed or modified element by element.
  
## Changelog

| Activity | What changed in the language |
|---|---|
| Lab 1 | Scanner implemented |
| Lab 2 | Parser implemented, Added live/mute/rest as boolean and nil literals
| Lab 3 | Evaluator implemented: expression evaluation, truthiness, and runtime errors |
| Lab 4 | Variables and scope: `track` declarations, assignment, `stream` statements, blocks, shadowing, lexical block scope |
| Lab 5 | Control flow (`if`/`else`, `while`, `for`), albums with `release`, arrays, and native functions (`playNote`, `playSequence`, `bpm`, `note`, `midi`, `transpose`, `octave`). Numbers became integer-only. |

