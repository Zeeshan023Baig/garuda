using System;
using System.Collections.Generic;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class RagDocument
    {
        public string FileName { get; set; }
        public string Content { get; set; }
        // Simple chunking: we might store the whole content or split it.
        // For a lightweight approach, let's keep the raw content and maybe a list of chunks if we get fancy.
        public List<string> Chunks { get; set; }

        public RagDocument(string fileName, string content)
        {
            this.FileName = fileName;
            this.Content = content;
            this.Chunks = new List<string>();
        }
    }
}
