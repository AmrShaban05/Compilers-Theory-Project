using System.Collections.Generic;

namespace Rynix
{
    public class ParseNode
    {
        public string Text;
        public List<ParseNode> Children = new List<ParseNode>();

        public ParseNode(string text)
        {
            Text = text;
        }

        public ParseNode Add(ParseNode child)
        {
            Children.Add(child);
            return child;
        }
    }
}
