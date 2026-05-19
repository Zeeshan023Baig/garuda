using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class RagService
    {
        private string knowledgeBaseDir;
        private List<RagDocument> documents;

        public RagService(string pluginDir)
        {
            this.knowledgeBaseDir = Path.Combine(pluginDir, "KnowledgeBase");
            this.documents = new List<RagDocument>();
            Initialize();
        }

        private void Initialize()
        {
            if (!Directory.Exists(knowledgeBaseDir))
            {
                Directory.CreateDirectory(knowledgeBaseDir);
                // Create a sample file if empty
                File.WriteAllText(Path.Combine(knowledgeBaseDir, "readme.txt"), 
                    "This is the Knowledge Base for Garuda AI. Add .txt or .md files here. The AI will read them to answer questions.");
            }

            LoadDocuments();
        }

        public void LoadDocuments()
        {
            documents.Clear();
            if (!Directory.Exists(knowledgeBaseDir)) return;

            string[] files = Directory.GetFiles(knowledgeBaseDir, "*.*", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                if (file.EndsWith(".txt") || file.EndsWith(".md"))
                {
                    try
                    {
                        string content = File.ReadAllText(file);
                        var doc = new RagDocument(Path.GetFileName(file), content);
                        
                        // Simple Chunking: Split by double newlines (paragraphs)
                        string[] chunks = content.Split(new[] { "\n\n", "\r\n\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                        doc.Chunks.AddRange(chunks);
                        
                        documents.Add(doc);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Error loading RAG file: " + file + " " + ex.Message);
                    }
                }
            }
        }

        public string Search(string query)
        {
            if (string.IsNullOrEmpty(query)) return "";

            var relevantChunks = new List<string>();
            var queryTerms = query.ToLower().Split(new[] { ' ', '?', '.', ',' }, StringSplitOptions.RemoveEmptyEntries)
                                  .Where(t => t.Length > 3) // Ignore short words
                                  .ToHashSet();

            if (queryTerms.Count == 0) return "";

            foreach (var doc in documents)
            {
                foreach (var chunk in doc.Chunks)
                {
                    int score = 0;
                    string lowerChunk = chunk.ToLower();
                    
                    foreach (var term in queryTerms)
                    {
                        if (lowerChunk.Contains(term))
                        {
                            score++;
                        }
                    }

                    // Threshold: at least 1 keyword match, prefer more.
                    // This is VERY basic. 
                    if (score > 0)
                    {
                        relevantChunks.Add(chunk);
                    }
                }
            }

            // Limit context size
            return string.Join("\n---\n", relevantChunks.OrderByDescending(c => c.Length).Take(3)); 
            // improved logic: Order by relevance (score) would be better, but we didn't store score.
            // Let's refine the search loop slightly to store score.
        }

        public string SearchBetter(string query)
        {
             if (string.IsNullOrEmpty(query)) return "";

            var scoredChunks = new List<Tuple<int, string>>();
            var queryTerms = query.ToLower().Split(new[] { ' ', '?', '.', ',' }, StringSplitOptions.RemoveEmptyEntries)
                                  .Where(t => t.Length > 2) // Ignore very short words
                                  .Distinct()
                                  .ToArray();

            if (queryTerms.Length == 0) return "";

            foreach (var doc in documents)
            {
                foreach (var chunk in doc.Chunks)
                {
                    int score = 0;
                    string lowerChunk = chunk.ToLower();
                    bool match = false;

                    foreach (var term in queryTerms)
                    {
                        // exact word match prefered, but contains is okay for now
                        if (lowerChunk.Contains(term))
                        {
                            score++;
                            match = true;
                        }
                    }

                    if (match)
                    {
                        scoredChunks.Add(new Tuple<int, string>(score, chunk));
                    }
                }
            }

            // Top 2 most relevant chunks to save tokens
            var topChunks = scoredChunks.OrderByDescending(x => x.Item1).Take(2).Select(x => x.Item2);
            return string.Join("\n---\n", topChunks);
        }
    }
}
