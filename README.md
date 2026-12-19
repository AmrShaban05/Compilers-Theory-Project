# Rynix Compiler — Compilers' Theory Project

A C# Windows Forms compiler project for the **Rynix** programming language, developed for the **Compilers' Theory** course (Computer Sciences, Third Year — Fifth Term). The project implements the core compiler front-end stages inside an interactive desktop interface.

---

## Compiler Pipeline

The compiler processes Rynix source code through three main stages:

1. **Lexical Analysis (`Scanner.cs` & `Token.cs`)** — Converts raw Rynix source code into a stream of tokens using regular expressions.
2. **Syntax Analysis (`Parser.cs` & `ParseNode.cs`)** — Parses the token stream using a recursive-descent parser and builds a parse tree.
3. **Semantic Analysis (`SemanticAnalyzer.cs`)** — Performs symbol-table management and semantic validation via `Symbol`, `SymbolTable`, and `SemanticAnalyzer` (`StartSemanticAnalysis`, `Analyze`).

---

## Project Milestones

| Milestone | Stage | Status | Key Components |
| :--- | :--- | :--- | :--- |
| **Milestone 1** | Lexical Analysis (Scanner) | Completed | `Scanner.cs`, `Token.cs` |
| **Milestone 2** | Syntax Analysis (Parser & CFG) | Completed | `Parser.cs`, `ParseNode.cs` (CFG construction, left-recursion & left-factoring elimination, terminal/production rules) |
| **Milestone 3** | Semantic Analysis | In Progress | `SemanticAnalyzer.cs` (wiring `StartSemanticAnalysis` into the `Run` flow in `MainForm.cs`) |

---

## Repository Structure

| File | Description |
| :--- | :--- |
| `RynixParser.csproj` | C# Windows Forms project configuration file. |
| `Program.cs` | Application entry point that launches `MainForm`. |
| `MainForm.cs` | Windows Forms UI containing the built-in sample program (`BankAccount` and `main`) and the `Run` handler where scanning and parsing execute. |
| `Scanner.cs` | Regex-based lexical analyzer (scanner) for tokenizing Rynix source code. |
| `Token.cs` | Data model representing a lexical token produced by the scanner. |
| `Parser.cs` | Recursive-descent parser implementing the Rynix grammar rules. |
| `ParseNode.cs` | Tree node model representing elements of the generated parse tree. |
| `SemanticAnalyzer.cs` | Starter/implementation file for semantic analysis containing `Symbol`, `SymbolTable`, and `SemanticAnalyzer` (`StartSemanticAnalysis`, `Analyze`). |
| `Rynix Programming Language.pdf` | Official language specification document for Rynix. |

---

## Getting Started

### Prerequisites

* **Operating System:** Windows (required for Windows Forms)
* **IDE / SDK:** Visual Studio with the **.NET desktop development** workload (or the .NET SDK matching the target framework specified in `RynixParser.csproj`)

### Clone the Repository

```bash
git clone [https://github.com/AmrShaban05/Compilers-Theory-Project.git](https://github.com/AmrShaban05/Compilers-Theory-Project.git)
cd Compilers-Theory-Project
```

### Run Using Visual Studio (Recommended)

1. Open `RynixParser.csproj` in Visual Studio.
2. Wait for project restoration to finish.
3. Press **F5** (or click **Start**) to build and launch the Windows Forms application.

### Run Using the .NET CLI

```bash
dotnet build
dotnet run
```

### Using the Application

1. Launch the application to open `MainForm`.
2. Use the preloaded sample program (`BankAccount` and `main`) or enter custom Rynix code matching `Rynix Programming Language.pdf`.
3. Trigger the **Run** action to execute lexical analysis and parsing and inspect the resulting output.

---

## Documentation

For the full grammar, language rules, and syntax reference, see `Rynix Programming Language.pdf` in the repository root.

---

## Contributing & Repository Notes

* When building locally, avoid committing generated `bin/` and `obj/` folders (add a C# / Visual Studio `.gitignore` before pushing build changes).
* **Author:** [AmrShaban05](https://github.com/AmrShaban05)
