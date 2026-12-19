using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Rynix
{
    public class MainForm : Form
    {
        TextBox txtCode = new TextBox();
        Button btnParse = new Button();
        ListView lvTokens = new ListView();
        ListBox lstErrors = new ListBox();
        TreeView tvTree = new TreeView();

        const string SampleCode = @"class BankAccount {
    var owner: String
    var balance: Float
    init(name: String, amount: Float) {
        owner = name
        balance = amount
    }
    fun deposit(value: Float): Void {
        balance = balance + value
    }
}

fun main(): Void {
    print(""Enter your name:"")
    var name: String = input()
    var account = new BankAccount(name, 1000.0)
    for i in 1..5 {
        account.deposit(100.0)
    }
    while account.balance < 2000 {
        account.deposit(50.0)
    }
    print(account.balance)
}
";

        public MainForm()
        {
            Text = "Rynix Parser";
            Size = new Size(1200, 800);

            // 1. text area for the Rynix code
            txtCode.Multiline = true;
            txtCode.ScrollBars = ScrollBars.Both;
            txtCode.WordWrap = false;
            txtCode.AcceptsTab = true;
            txtCode.Font = new Font("Consolas", 10);
            txtCode.Dock = DockStyle.Fill;
            txtCode.Text = SampleCode.Replace("\r\n", "\n").Replace("\n", "\r\n");

            // 3. lexeme-to-token table
            lvTokens.View = View.Details;
            lvTokens.FullRowSelect = true;
            lvTokens.GridLines = true;
            lvTokens.Columns.Add("Lexeme", 200);
            lvTokens.Columns.Add("Token", 150);
            lvTokens.Columns.Add("Line", 60);
            lvTokens.Columns.Add("Col", 60);
            lvTokens.Dock = DockStyle.Fill;

            // 2. errors list (scanner + parser)
            lstErrors.Font = new Font("Consolas", 9);
            lstErrors.HorizontalScrollbar = true;
            lstErrors.Dock = DockStyle.Fill;

            // 4. parse tree
            tvTree.Dock = DockStyle.Fill;

            btnParse.Text = "Parse";
            btnParse.Width = 100;
            btnParse.Height = 30;
            btnParse.Click += delegate { Run(); };

            var top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.Controls.Add(btnParse);

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 2;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

            layout.Controls.Add(top, 0, 0);
            layout.SetColumnSpan(top, 2);
            layout.Controls.Add(Group("Rynix Code", txtCode), 0, 1);
            layout.Controls.Add(Group("Parse Tree", tvTree), 1, 1);
            layout.Controls.Add(Group("Lexeme-to-Token Table", lvTokens), 0, 2);
            layout.Controls.Add(Group("Errors List", lstErrors), 1, 2);

            Controls.Add(layout);
        }

        static GroupBox Group(string title, Control child)
        {
            var g = new GroupBox();
            g.Text = title;
            g.Dock = DockStyle.Fill;
            g.Controls.Add(child);
            return g;
        }

        void Run()
        {
            // scanning phase
            ScanResult scan = new Scanner().Scan(txtCode.Text);
            List<Token> tokens = scan.Tokens;

            // parsing phase
            var parser = new Parser(tokens);
            ParseNode root = parser.Parse();

            // semantic analysis phase
            var semantic = new SemanticAnalyzer();
            if (parser.Errors.Count == 0)
            {
                semantic.Analyze(root);
            }

            // lexeme-to-token table
            lvTokens.Items.Clear();
            foreach (Token t in tokens)
            {
                if (t.Type == TokenType.EOF) continue;
                lvTokens.Items.Add(new ListViewItem(
                    new string[] { t.Lexeme, t.Type.ToString(), t.Line.ToString(), t.Column.ToString() }));
            }

            // errors: scanning errors then parsing errors
            lstErrors.Items.Clear();
            foreach (LexicalError e in scan.Errors) lstErrors.Items.Add(e.ToString());
            foreach (string e in parser.Errors) lstErrors.Items.Add(e);
            foreach (string e in semantic.Errors) lstErrors.Items.Add(e);

            // parse tree
            tvTree.BeginUpdate();
            tvTree.Nodes.Clear();
            tvTree.Nodes.Add(ToTreeNode(root));
            tvTree.ExpandAll();
            tvTree.EndUpdate();
            if (tvTree.Nodes.Count > 0) tvTree.Nodes[0].EnsureVisible();
        }

        static TreeNode ToTreeNode(ParseNode p)
        {
            var node = new TreeNode(p.Text);
            foreach (ParseNode c in p.Children) node.Nodes.Add(ToTreeNode(c));
            return node;
        }
    }
}
