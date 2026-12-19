using System;
using System.Collections.Generic;
using System.Linq;

namespace Rynix
{
    public class Symbol
    {
        public string Name { get; set; }
        public string Type { get; set; }        // Int, Float, String, Bool, Char, Void, Array<Int>, ClassName
        public string Kind { get; set; }        // Variable, Constant, Function, Class, Parameter, Constructor
        public string Scope { get; set; }       // Hierarchical scope: "Global", "Global.main", "Global.Student"
        public List<string> ParamTypes { get; set; } = new List<string>(); // For Functions & Constructors

        public Symbol(string name, string type, string kind, string scope)
        {
            Name = name;
            Type = type;
            Kind = kind;
            Scope = scope;
        }
    }

    public class SymbolTable
    {
        public List<Symbol> Symbols = new List<Symbol>();

        // Rule 1: Check duplicate in the EXACT current scope
        public bool ExistsInCurrentScope(string name, string currentScope)
        {
            return Symbols.Any(s => s.Name == name && s.Scope == currentScope);
        }

        // Check duplicate function/constructor overloading or exact match
        public bool ExistsFunction(string name, string currentScope)
        {
            return Symbols.Any(s => s.Name == name && s.Scope == currentScope && (s.Kind == "Function" || s.Kind == "Constructor"));
        }

        public void Add(Symbol symbol)
        {
            Symbols.Add(symbol);
        }

        // Rule 2 & 9: Hierarchical lookup from inner scope outward to Global
        public Symbol Lookup(string name, string currentScope)
        {
            string scope = currentScope;
            while (!string.IsNullOrEmpty(scope))
            {
                var found = Symbols.FirstOrDefault(s => s.Name == name && s.Scope == scope);
                if (found != null) return found;

                int lastDot = scope.LastIndexOf('.');
                if (lastDot == -1) break;
                scope = scope.Substring(0, lastDot);
            }
            return null;
        }

        // Lookup a member (field or method) inside a specific class scope
        public Symbol LookupMember(string className, string memberName)
        {
            string classScope = "Global." + className;
            return Symbols.FirstOrDefault(s => s.Name == memberName && s.Scope == classScope);
        }
    }

    public class SemanticAnalyzer
    {
        public SymbolTable Table = new SymbolTable();
        public List<string> Errors = new List<string>();

        private string _currentScope = "Global";
        private string _currentFunctionReturnType = null;
        private int _loopDepth = 0;
        private int _blockCounter = 0;

        private static readonly HashSet<string> BuiltInTypes = new HashSet<string>
        {
            "Int", "Float", "String", "Bool", "Char", "Void"
        };

        public void Analyze(ParseNode root)
        {
            Table = new SymbolTable();
            Errors.Clear();
            _currentScope = "Global";
            _currentFunctionReturnType = null;
            _loopDepth = 0;
            _blockCounter = 0;

            if (root != null)
                Traverse(root);
        }

        // ---------- Helper Methods for ParseNode ----------
        // Note: Adjust .Text / .Children if ParseNode uses different property names (e.g., .Name)
        private string GetNodeText(ParseNode n) => n?.Text ?? "";
        private List<ParseNode> GetChildren(ParseNode n) => n?.Children ?? new List<ParseNode>();

        private string ExtractLexeme(ParseNode terminalNode)
        {
            string text = GetNodeText(terminalNode);
            int idx = text.IndexOf(": ");
            return idx >= 0 ? text.Substring(idx + 2) : text;
        }

        private bool IsTerminalType(ParseNode n, string prefix)
        {
            return GetNodeText(n).StartsWith(prefix + ": ");
        }

        private void AddError(string msg)
        {
            if (!Errors.Contains("Semantic Error: " + msg))
                Errors.Add("Semantic Error: " + msg);
        }

        private bool IsValidType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName) || typeName == "Error") return true;
            if (BuiltInTypes.Contains(typeName)) return true;
            if (typeName.StartsWith("Array<") && typeName.EndsWith(">"))
            {
                string inner = typeName.Substring(6, typeName.Length - 7);
                return IsValidType(inner);
            }
            // Check if it's a declared Class
            var cls = Table.Lookup(typeName, "Global");
            return cls != null && cls.Kind == "Class";
        }

        private bool AreTypesCompatible(string targetType, string valueType)
        {
            if (targetType == "Error" || valueType == "Error" || string.IsNullOrEmpty(targetType) || string.IsNullOrEmpty(valueType))
                return true;
            if (targetType == valueType) return true;
            // Allow Int -> Float promotion if needed, or strict match:
            if (targetType == "Float" && valueType == "Int") return true;
            // Allow null assignment to String, Array, or Class objects
            if (valueType == "null" && !BuiltInTypes.Except(new[] { "String" }).Contains(targetType))
                return true;
            return false;
        }

        // ---------- Main Tree Traversal ----------

        private void Traverse(ParseNode node)
        {
            if (node == null) return;
            string rule = GetNodeText(node);
            var children = GetChildren(node);

            switch (rule)
            {
                case "ClassDecl":
                    HandleClassDecl(children);
                    break;

                case "FunDecl":
                    HandleFunDecl(children);
                    break;

                case "Constructor":
                    HandleConstructor(children);
                    break;

                case "VarDecl":
                    HandleVarDecl(children);
                    break;

                case "ValDecl":
                    HandleValDecl(children);
                    break;

                case "Statement":
                    HandleStatement(children);
                    break;

                case "IfStmt":
                    HandleIfStmt(children);
                    break;

                case "WhileStmt":
                    HandleWhileStmt(children);
                    break;

                case "ForStmt":
                    HandleForStmt(children);
                    break;

                case "ReturnStmt":
                    HandleReturnStmt(children);
                    break;

                case "BreakStmt":
                case "ContinueStmt":
                    if (_loopDepth == 0)
                        AddError($"'{rule.Replace("Stmt", "").ToLower()}' statement used outside of a loop.");
                    break;

                case "PrintStmt":
                    // print ( Expression ) -> Rule 5: verify expression inside print is valid
                    EvaluateExpression(children[2]);
                    break;

                default:
                    foreach (var child in children)
                        Traverse(child);
                    break;
            }
        }

        // ---------- Declarations ----------

        private void HandleClassDecl(List<ParseNode> children)
        {
            // ClassDecl -> class identifier { ClassMembers }
            string className = ExtractLexeme(children[1]);

            if (Table.ExistsInCurrentScope(className, _currentScope))
                AddError($"Duplicate class declaration '{className}'.");
            else
                Table.Add(new Symbol(className, className, "Class", _currentScope));

            string prevScope = _currentScope;
            _currentScope = _currentScope + "." + className;

            Traverse(children[3]); // ClassMembers

            _currentScope = prevScope;
        }

        private void HandleFunDecl(List<ParseNode> children)
        {
            // FunDecl -> fun identifier ( ParamList ) : RetType Block
            string funName = ExtractLexeme(children[1]);
            var parameters = ExtractParams(children[3]);
            string retType = ParseRetType(children[6]);

            if (!IsValidType(retType))
                AddError($"Unknown return type '{retType}' for function '{funName}'.");

            if (Table.ExistsFunction(funName, _currentScope))
            {
                AddError($"Duplicate function declaration '{funName}' in scope '{_currentScope}'.");
            }
            else
            {
                var funSymbol = new Symbol(funName, retType, "Function", _currentScope);
                funSymbol.ParamTypes = parameters.Select(p => p.Type).ToList();
                Table.Add(funSymbol);
            }

            string prevScope = _currentScope;
            string prevRetType = _currentFunctionReturnType;

            _currentScope = _currentScope + "." + funName;
            _currentFunctionReturnType = retType;

            // Add parameters to function's local scope
            foreach (var p in parameters)
            {
                if (Table.ExistsInCurrentScope(p.Name, _currentScope))
                    AddError($"Duplicate parameter '{p.Name}' in function '{funName}'.");
                else if (!IsValidType(p.Type))
                    AddError($"Unknown parameter type '{p.Type}' for '{p.Name}'.");
                else
                    Table.Add(new Symbol(p.Name, p.Type, "Parameter", _currentScope));
            }

            Traverse(children[7]); // Block

            _currentScope = prevScope;
            _currentFunctionReturnType = prevRetType;
        }

        private void HandleConstructor(List<ParseNode> children)
        {
            // Constructor -> init ( ParamList ) Block
            var parameters = ExtractParams(children[2]);

            if (Table.ExistsFunction("init", _currentScope))
            {
                AddError($"Duplicate constructor 'init' in class.");
            }
            else
            {
                var initSym = new Symbol("init", "Void", "Constructor", _currentScope);
                initSym.ParamTypes = parameters.Select(p => p.Type).ToList();
                Table.Add(initSym);
            }

            string prevScope = _currentScope;
            string prevRetType = _currentFunctionReturnType;
            _currentScope = _currentScope + ".init";
            _currentFunctionReturnType = "Void";

            foreach (var p in parameters)
            {
                if (Table.ExistsInCurrentScope(p.Name, _currentScope))
                    AddError($"Duplicate parameter '{p.Name}' in constructor.");
                else
                    Table.Add(new Symbol(p.Name, p.Type, "Parameter", _currentScope));
            }

            Traverse(children[4]); // Block

            _currentScope = prevScope;
            _currentFunctionReturnType = prevRetType;
        }

        private void HandleVarDecl(List<ParseNode> children)
        {
            // VarDecl -> var identifier VarTail
            string varName = ExtractLexeme(children[1]);
            var varTail = GetChildren(children[2]);

            if (Table.ExistsInCurrentScope(varName, _currentScope))
            {
                AddError($"Duplicate variable declaration '{varName}' in current scope.");
                return;
            }

            string declaredType = null;
            string exprType = null;

            if (GetNodeText(varTail[0]) == ":")
            {
                // VarTail -> : Type VarInit
                declaredType = ParseType(varTail[1]);
                if (!IsValidType(declaredType))
                    AddError($"Unknown type '{declaredType}' for variable '{varName}'.");

                var varInit = GetChildren(varTail[2]);
                if (varInit.Count > 1 && GetNodeText(varInit[0]) == "=")
                {
                    exprType = EvaluateExpression(varInit[1]);
                    if (!AreTypesCompatible(declaredType, exprType))
                        AddError($"Type mismatch: cannot assign '{exprType}' to variable '{varName}' of type '{declaredType}'.");
                }
            }
            else if (GetNodeText(varTail[0]) == "=")
            {
                // VarTail -> = Expression (Type inference)
                exprType = EvaluateExpression(varTail[1]);
                declaredType = exprType;
            }

            Table.Add(new Symbol(varName, declaredType ?? "Error", "Variable", _currentScope));
        }

        private void HandleValDecl(List<ParseNode> children)
        {
            // ValDecl -> val identifier : Type = Expression
            string valName = ExtractLexeme(children[1]);
            string declaredType = ParseType(children[3]);
            string exprType = EvaluateExpression(children[5]);

            if (Table.ExistsInCurrentScope(valName, _currentScope))
            {
                AddError($"Duplicate constant declaration '{valName}' in current scope.");
                return;
            }

            if (!IsValidType(declaredType))
                AddError($"Unknown type '{declaredType}' for constant '{valName}'.");

            if (!AreTypesCompatible(declaredType, exprType))
                AddError($"Type mismatch: cannot assign '{exprType}' to constant '{valName}' of type '{declaredType}'.");

            Table.Add(new Symbol(valName, declaredType, "Constant", _currentScope));
        }

        // ---------- Statements & Control Flow ----------

        private void HandleStatement(List<ParseNode> children)
        {
            // Check if Statement starts with Identifier: Statement -> identifier StmtTail
            if (IsTerminalType(children[0], "Identifier"))
            {
                string idName = ExtractLexeme(children[0]);
                var stmtTail = GetChildren(children[1]);
                string firstTail = GetNodeText(stmtTail[0]);

                var sym = Table.Lookup(idName, _currentScope);

                if (firstTail == "=")
                {
                    // Assignment: id = Expression
                    if (sym == null)
                    {
                        AddError($"Undeclared variable '{idName}'.");
                        EvaluateExpression(stmtTail[1]);
                        return;
                    }
                    if (sym.Kind == "Constant")
                        AddError($"Cannot reassign constant '{idName}' declared with 'val'.");
                    if (sym.Kind == "Function" || sym.Kind == "Class")
                        AddError($"Cannot assign a value to {sym.Kind.ToLower()} '{idName}'.");

                    string rhsType = EvaluateExpression(stmtTail[1]);
                    if (!AreTypesCompatible(sym.Type, rhsType))
                        AddError($"Assignment type mismatch: cannot assign '{rhsType}' to '{idName}' of type '{sym.Type}'.");
                }
                else if (firstTail == "[")
                {
                    // Array index assignment: id [ Expr ] = Expr
                    string indexType = EvaluateExpression(stmtTail[1]);
                    string rhsType = EvaluateExpression(stmtTail[4]);

                    if (sym == null)
                    {
                        AddError($"Undeclared array '{idName}'.");
                        return;
                    }
                    if (indexType != "Int" && indexType != "Error")
                        AddError($"Array index must be of type 'Int', found '{indexType}'.");

                    if (!sym.Type.StartsWith("Array<"))
                        AddError($"Variable '{idName}' is not an array.");
                    else
                    {
                        string elemType = sym.Type.Substring(6, sym.Type.Length - 7);
                        if (!AreTypesCompatible(elemType, rhsType))
                            AddError($"Cannot assign '{rhsType}' to element of '{sym.Type}'.");
                    }
                }
                else if (firstTail == "(")
                {
                    // Function call statement: id ( ExprList )
                    var argTypes = EvaluateExprList(stmtTail[1]);
                    CheckFunctionCall(idName, _currentScope, argTypes);
                }
                else if (firstTail == ".")
                {
                    // Object member access: id . memberName MemberTail
                    string memberName = ExtractLexeme(stmtTail[1]);
                    var memberTail = GetChildren(stmtTail[2]);

                    if (sym == null)
                    {
                        AddError($"Undeclared object '{idName}'.");
                        return;
                    }

                    var memberSym = Table.LookupMember(sym.Type, memberName);
                    if (memberSym == null)
                    {
                        AddError($"Class '{sym.Type}' has no member named '{memberName}'.");
                        return;
                    }

                    if (GetNodeText(memberTail[0]) == "=")
                    {
                        // obj.prop = Expression
                        if (memberSym.Kind == "Constant")
                            AddError($"Cannot modify constant property '{memberName}'.");
                        string rhsType = EvaluateExpression(memberTail[1]);
                        if (!AreTypesCompatible(memberSym.Type, rhsType))
                            AddError($"Cannot assign '{rhsType}' to property '{memberName}' of type '{memberSym.Type}'.");
                    }
                    else if (GetNodeText(memberTail[0]) == "(")
                    {
                        // obj.method(ExprList)
                        var argTypes = EvaluateExprList(memberTail[1]);
                        if (memberSym.Kind != "Function")
                            AddError($"'{memberName}' is not a method of class '{sym.Type}'.");
                        else
                            CompareArguments(memberName, memberSym.ParamTypes, argTypes);
                    }
                }
            }
            else
            {
                Traverse(children[0]);
            }
        }

        private void HandleIfStmt(List<ParseNode> children)
        {
            // IfStmt -> if Condition Block ElseClause
            CheckCondition(children[1]);

            string prevScope = _currentScope;
            _currentScope = $"{prevScope}.If_{++_blockCounter}";
            Traverse(children[2]); // Block
            _currentScope = prevScope;

            var elseChildren = GetChildren(children[3]);
            if (elseChildren.Count > 1) // else Block
            {
                _currentScope = $"{prevScope}.Else_{++_blockCounter}";
                Traverse(elseChildren[1]);
                _currentScope = prevScope;
            }
        }

        private void HandleWhileStmt(List<ParseNode> children)
        {
            // WhileStmt -> while Condition Block
            CheckCondition(children[1]);

            string prevScope = _currentScope;
            _currentScope = $"{prevScope}.While_{++_blockCounter}";
            _loopDepth++;

            Traverse(children[2]); // Block

            _loopDepth--;
            _currentScope = prevScope;
        }

        private void HandleForStmt(List<ParseNode> children)
        {
            // ForStmt -> for identifier in Expression RangeTail Block
            string iterName = ExtractLexeme(children[1]);
            string firstExprType = EvaluateExpression(children[3]);
            var rangeTail = GetChildren(children[4]);

            string iterType = "Int";
            if (rangeTail.Count > 1 && GetNodeText(rangeTail[0]) == "..")
            {
                // Range loop: for i in 1..10
                string secondExprType = EvaluateExpression(rangeTail[1]);
                if (firstExprType != "Int" && firstExprType != "Error")
                    AddError($"For-loop range start must be 'Int', found '{firstExprType}'.");
                if (secondExprType != "Int" && secondExprType != "Error")
                    AddError($"For-loop range end must be 'Int', found '{secondExprType}'.");
                iterType = "Int";
            }
            else
            {
                // Collection loop: for item in array
                if (firstExprType.StartsWith("Array<") && firstExprType.EndsWith(">"))
                    iterType = firstExprType.Substring(6, firstExprType.Length - 7);
                else if (firstExprType != "Error")
                    AddError($"For-loop target must be a range or an Array, found '{firstExprType}'.");
            }

            string prevScope = _currentScope;
            _currentScope = $"{prevScope}.For_{++_blockCounter}";
            _loopDepth++;

            // Declare loop variable inside loop's local scope
            Table.Add(new Symbol(iterName, iterType, "Variable", _currentScope));

            Traverse(children[5]); // Block

            _loopDepth--;
            _currentScope = prevScope;
        }

        private void HandleReturnStmt(List<ParseNode> children)
        {
            // ReturnStmt -> return Expression
            string exprType = EvaluateExpression(children[1]);

            if (_currentFunctionReturnType == null)
            {
                AddError("'return' statement outside of a function.");
                return;
            }

            if (_currentFunctionReturnType == "Void")
                AddError("Void function cannot return a value.");
            else if (!AreTypesCompatible(_currentFunctionReturnType, exprType))
                AddError($"Return type mismatch: expected '{_currentFunctionReturnType}', found '{exprType}'.");
        }

        // ---------- Rule 6: Condition Checking ----------

        private void CheckCondition(ParseNode condNode)
        {
            // Condition -> Expression CondTail
            var children = GetChildren(condNode);
            string leftType = EvaluateExpression(children[0]);
            var condTail = GetChildren(children[1]);

            if (condTail.Count == 1 && GetNodeText(condTail[0]) == "ε")
            {
                // Single expression condition: must be Bool (e.g., if finished { ... })
                if (leftType != "Bool" && leftType != "Error")
                    AddError($"Condition expression must evaluate to 'Bool', found '{leftType}'.");
            }
            else if (condTail.Count == 2)
            {
                // Relational comparison: Expression RelOp Expression
                string op = GetNodeText(GetChildren(condTail[0])[0]);
                string rightType = EvaluateExpression(condTail[1]);

                if (leftType == "Error" || rightType == "Error") return;

                if (op == "==" || op == "!=")
                {
                    if (!AreTypesCompatible(leftType, rightType) && !AreTypesCompatible(rightType, leftType))
                        AddError($"Cannot compare incompatible types '{leftType}' and '{rightType}' with '{op}'.");
                }
                else // <, >, <=, >=
                {
                    bool leftNum = leftType == "Int" || leftType == "Float";
                    bool rightNum = rightType == "Int" || rightType == "Float";
                    if (!leftNum || !rightNum)
                        AddError($"Relational operator '{op}' requires numeric operands, found '{leftType}' and '{rightType}'.");
                }
            }
        }

        // ---------- Rule 4: Expression Type Evaluation ----------

        private string EvaluateExpression(ParseNode exprNode)
        {
            // Expression -> Term Exp
            var children = GetChildren(exprNode);
            string termType = EvaluateTerm(children[0]);
            return EvaluateExpTail(termType, children[1]);
        }

        private string EvaluateExpTail(string leftType, ParseNode expNode)
        {
            // Exp -> AddOp Term Exp | ε
            var children = GetChildren(expNode);
            if (children.Count == 1 && GetNodeText(children[0]) == "ε")
                return leftType;

            string op = GetNodeText(GetChildren(children[0])[0]);
            string rightType = EvaluateTerm(children[1]);
            string resultType = CheckBinaryOp(op, leftType, rightType);
            return EvaluateExpTail(resultType, children[2]);
        }

        private string EvaluateTerm(ParseNode termNode)
        {
            // Term -> Factor Ter
            var children = GetChildren(termNode);
            string factorType = EvaluateFactor(children[0]);
            return EvaluateTerTail(factorType, children[1]);
        }

        private string EvaluateTerTail(string leftType, ParseNode terNode)
        {
            // Ter -> MultOp Factor Ter | ε
            var children = GetChildren(terNode);
            if (children.Count == 1 && GetNodeText(children[0]) == "ε")
                return leftType;

            string op = GetNodeText(GetChildren(children[0])[0]);
            string rightType = EvaluateFactor(children[1]);
            string resultType = CheckBinaryOp(op, leftType, rightType);
            return EvaluateTerTail(resultType, children[2]);
        }

        private string CheckBinaryOp(string op, string left, string right)
        {
            if (left == "Error" || right == "Error") return "Error";

            // String concatenation with '+'
            if (op == "+" && left == "String" && right == "String")
                return "String";

            bool leftNum = left == "Int" || left == "Float";
            bool rightNum = right == "Int" || right == "Float";

            if (!leftNum || !rightNum)
            {
                AddError($"Operator '{op}' cannot be applied to types '{left}' and '{right}'.");
                return "Error";
            }

            if (op == "%" && (left != "Int" || right != "Int"))
            {
                AddError($"Modulus operator '%' requires 'Int' operands, found '{left}' and '{right}'.");
                return "Error";
            }

            return (left == "Float" || right == "Float") ? "Float" : "Int";
        }

        private string EvaluateFactor(ParseNode factorNode)
        {
            var children = GetChildren(factorNode);
            if (children.Count == 0) return "Error";

            string first = GetNodeText(children[0]);

            if (first.StartsWith("IntLiteral:")) return "Int";
            if (first.StartsWith("FloatLiteral:")) return "Float";
            if (first.StartsWith("StringLiteral:")) return "String";
            if (first.StartsWith("CharLiteral:")) return "Char";
            if (first == "true" || first == "false") return "Bool";
            if (first == "null") return "null";

            if (first == "-")
            {
                string t = EvaluateFactor(children[1]);
                if (t != "Int" && t != "Float" && t != "Error")
                {
                    AddError($"Unary '-' cannot be applied to type '{t}'.");
                    return "Error";
                }
                return t;
            }

            if (first == "(")
                return EvaluateExpression(children[1]);

            if (first == "[")
            {
                // Array literal: [ ExprList ]
                var elemTypes = EvaluateExprList(children[1]);
                if (elemTypes.Count == 0) return "Array<Void>";
                string baseType = elemTypes[0];
                foreach (var t in elemTypes)
                {
                    if (!AreTypesCompatible(baseType, t))
                    {
                        AddError($"Array elements must have the same type; found '{baseType}' and '{t}'.");
                        return "Error";
                    }
                }
                return $"Array<{baseType}>";
            }

            if (first == "new")
            {
                // Object instantiation: new identifier ( ExprList )
                string className = ExtractLexeme(children[1]);
                var argTypes = EvaluateExprList(children[3]);

                var classSym = Table.Lookup(className, "Global");
                if (classSym == null || classSym.Kind != "Class")
                {
                    AddError($"Undeclared class '{className}'.");
                    return "Error";
                }

                // Check constructor 'init' arguments if defined
                var initSym = Table.LookupMember(className, "init");
                if (initSym != null)
                {
                    CompareArguments($"{className}.init", initSym.ParamTypes, argTypes);
                }
                else if (argTypes.Count > 0)
                {
                    AddError($"Class '{className}' has no constructor taking {argTypes.Count} arguments.");
                }

                return className;
            }

            if (first == "input")
            {
                // Rule 5: Built-in input() returns String
                return "String";
            }

            if (first.StartsWith("Identifier:"))
            {
                string idName = ExtractLexeme(children[0]);
                var factorTail = GetChildren(children[1]);
                string tailFirst = GetNodeText(factorTail[0]);

                if (tailFirst == "ε")
                {
                    // Plain variable access
                    var sym = Table.Lookup(idName, _currentScope);
                    if (sym == null)
                    {
                        AddError($"Undeclared identifier '{idName}'.");
                        return "Error";
                    }
                    return sym.Type;
                }
                else if (tailFirst == "[")
                {
                    // Array indexing: id [ Expr ]
                    string idxType = EvaluateExpression(factorTail[1]);
                    var sym = Table.Lookup(idName, _currentScope);
                    if (sym == null)
                    {
                        AddError($"Undeclared array '{idName}'.");
                        return "Error";
                    }
                    if (idxType != "Int" && idxType != "Error")
                        AddError($"Array index must be 'Int', found '{idxType}'.");

                    if (!sym.Type.StartsWith("Array<"))
                    {
                        AddError($"Cannot index non-array variable '{idName}' of type '{sym.Type}'.");
                        return "Error";
                    }
                    return sym.Type.Substring(6, sym.Type.Length - 7);
                }
                else if (tailFirst == "(")
                {
                    // Function call expression: id ( ExprList )
                    var argTypes = EvaluateExprList(factorTail[1]);
                    return CheckFunctionCall(idName, _currentScope, argTypes);
                }
                else if (tailFirst == ".")
                {
                    // Member access or method call: id . memberName CallTail
                    string memberName = ExtractLexeme(factorTail[1]);
                    var callTail = GetChildren(factorTail[2]);
                    var sym = Table.Lookup(idName, _currentScope);

                    if (sym == null)
                    {
                        AddError($"Undeclared identifier '{idName}'.");
                        return "Error";
                    }

                    // Built-in Array.length property (Section 17.1 in Rynix spec)
                    if (sym.Type.StartsWith("Array<") && memberName == "length" && GetNodeText(callTail[0]) == "ε")
                    {
                        return "Int";
                    }

                    var memberSym = Table.LookupMember(sym.Type, memberName);
                    if (memberSym == null)
                    {
                        AddError($"Type '{sym.Type}' has no member '{memberName}'.");
                        return "Error";
                    }

                    if (GetNodeText(callTail[0]) == "(")
                    {
                        var argTypes = EvaluateExprList(callTail[1]);
                        if (memberSym.Kind != "Function")
                        {
                            AddError($"'{memberName}' is not a method.");
                            return "Error";
                        }
                        CompareArguments(memberName, memberSym.ParamTypes, argTypes);
                        return memberSym.Type;
                    }
                    else
                    {
                        return memberSym.Type;
                    }
                }
            }

            return "Error";
        }

        // ---------- Rule 7 & 8: Function Call & Arguments Checking ----------

        private string CheckFunctionCall(string funName, string scope, List<string> argTypes)
        {
            var sym = Table.Lookup(funName, scope);
            if (sym == null)
            {
                AddError($"Undeclared function '{funName}'.");
                return "Error";
            }
            if (sym.Kind != "Function")
            {
                AddError($"'{funName}' is not a function.");
                return "Error";
            }

            CompareArguments(funName, sym.ParamTypes, argTypes);
            return sym.Type;
        }

        private void CompareArguments(string funName, List<string> expectedParams, List<string> actualArgs)
        {
            if (expectedParams.Count != actualArgs.Count)
            {
                AddError($"Function '{funName}' expects {expectedParams.Count} argument(s), but {actualArgs.Count} were provided.");
                return;
            }

            for (int i = 0; i < expectedParams.Count; i++)
            {
                if (!AreTypesCompatible(expectedParams[i], actualArgs[i]))
                {
                    AddError($"Argument {i + 1} of '{funName}': expected '{expectedParams[i]}', found '{actualArgs[i]}'.");
                }
            }
        }

        // ---------- Grammar Helper Extractors ----------

        private List<(string Name, string Type)> ExtractParams(ParseNode paramListNode)
        {
            var list = new List<(string Name, string Type)>();
            var children = GetChildren(paramListNode);
            if (children.Count == 1 && GetNodeText(children[0]) == "ε")
                return list;

            // ParamList -> Params -> Param ParTail
            var paramsNode = GetChildren(children[0]);
            ExtractParam(paramsNode[0], list);
            ExtractParTail(paramsNode[1], list);
            return list;
        }

        private void ExtractParam(ParseNode paramNode, List<(string Name, string Type)> list)
        {
            // Param -> identifier : Type
            var children = GetChildren(paramNode);
            string name = ExtractLexeme(children[0]);
            string type = ParseType(children[2]);
            list.Add((name, type));
        }

        private void ExtractParTail(ParseNode parTailNode, List<(string Name, string Type)> list)
        {
            // ParTail -> , Param ParTail | ε
            var children = GetChildren(parTailNode);
            if (children.Count > 1)
            {
                ExtractParam(children[1], list);
                ExtractParTail(children[2], list);
            }
        }

        private string ParseRetType(ParseNode retTypeNode)
        {
            var children = GetChildren(retTypeNode);
            if (GetNodeText(children[0]) == "Void") return "Void";
            return ParseType(children[0]);
        }

        private string ParseType(ParseNode typeNode)
        {
            // Type -> Int | Float | String | Bool | Char | Array < Type > | identifier
            var children = GetChildren(typeNode);
            string first = GetNodeText(children[0]);
            if (first == "Array")
            {
                string inner = ParseType(children[2]);
                return $"Array<{inner}>";
            }
            if (first.StartsWith("Identifier:"))
                return ExtractLexeme(children[0]);

            return first; // Int, Float, String, Bool, Char
        }

        private List<string> EvaluateExprList(ParseNode exprListNode)
        {
            var list = new List<string>();
            var children = GetChildren(exprListNode);
            if (children.Count == 1 && GetNodeText(children[0]) == "ε")
                return list;

            // ExprList -> Exprs -> Expression ExprTail
            var exprsNode = GetChildren(children[0]);
            list.Add(EvaluateExpression(exprsNode[0]));
            EvaluateExprTailList(exprsNode[1], list);
            return list;
        }

        private void EvaluateExprTailList(ParseNode exprTailNode, List<string> list)
        {
            // ExprTail -> , Expression ExprTail | ε
            var children = GetChildren(exprTailNode);
            if (children.Count > 1)
            {
                list.Add(EvaluateExpression(children[1]));
                EvaluateExprTailList(children[2], list);
            }
        }
    }
}
