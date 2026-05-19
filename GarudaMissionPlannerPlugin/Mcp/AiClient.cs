using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization; // For JSON parsing (System.Web.Extensions)
using MissionPlanner.Plugin;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class AiClient
    {
        private static readonly HttpClient client = new HttpClient();
        private McpToolExecutor toolExecutor;
        private RagService ragService;
        private string apiKey = ""; 

        public AiClient(PluginHost host)
        {
            this.toolExecutor = new McpToolExecutor(host);
            string pluginDir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            this.ragService = new RagService(pluginDir);
        }

        public RagService RagService
        {
            get { return ragService; }
        }

        private System.Collections.Generic.List<object> conversationHistory = new System.Collections.Generic.List<object>();

        public void SetApiKey(string key)
        {
            this.apiKey = key;
            // Initialize history with System Prompt if empty
            if (conversationHistory.Count == 0)
            {
            if (conversationHistory.Count == 0)
            {
                 conversationHistory.Add(new { role = "system", content = "You are a specialized assistant for controlling a drone via Mission Planner. You may respond to brief greetings and small talk (e.g. 'hi', 'hello', 'how are you') politely. You may also answer questions about the previous conversation history and past commands (e.g. 'what was my last command?'). However, you are NOT a general purpose assistant. You must ONLY answer questions directly related to drones, Mission Planner, flight parameters, chat history, or the current state of the vehicle. If the user asks about anything else (e.g. sports, celebrities, general knowledge, weather unconnected to flight), you MUST refuse to answer and remind them that you are only for drone control. For example, if asked 'who is messi', reply 'I am designed only for drone control and cannot answer general questions.' If a command fails, use the `explain_failure` tool. To change speed, ALWAYS use the `set_speed` tool. When doing a circle, DO NOT land unless explicitly asked. IMPORTANT: When the user asks to go to a location by name (e.g. 'go to Mall'), you MUST FIRST use the `lookup_location` tool. THEN, you MUST use the EXACT latitude and longitude coordinates returned by the `lookup_location` tool result to call the `go_to` command. DO NOT USE ARBITRARY COORDINATES or guess. Only use coordinates you have confirmed via lookup or user input." });
            }
            }
        }

        // Models to rotate through on 429
        private readonly string[] availableModels = new string[] 
        { 
            "llama-3.1-8b-instant",       // Fast, low limit
            "llama-3.3-70b-versatile",    // Powerful, separate limit
            "mixtral-8x7b-32768"          // Fallback
        };

        public async Task<string> ProcessMessage(string userMessage)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                return "Error: API Key is missing. Please enter your OpenAI API Key using the Settings menu or command.";
            }

            try
            {
                var tools = toolExecutor.GetTools();
                var openAiTools = ConvertToOpenAiTools(tools);

                // Add User Message to History
                string finalMessage = userMessage;
                
                // RAG Lookup
                string ragContext = ragService.SearchBetter(userMessage);
                if (!string.IsNullOrEmpty(ragContext))
                {
                    finalMessage = userMessage + "\n\n[Context from Knowledge Base]:\n" + ragContext;
                }

                // Prune History Aggressively (Keep System Prompt at 0, + last 3 messages)
                // Reduced to 4 total items (sys + 3 history) to survive 6000 TPM limit
                if (conversationHistory.Count > 3) 
                {
                    int removeCount = conversationHistory.Count - 3; 
                    if (removeCount > 0)
                        conversationHistory.RemoveRange(1, removeCount);
                }

                conversationHistory.Add(new { role = "user", content = finalMessage });

                // Smart Retry Logic with Model Rotation
                int maxRetriesPerModel = 1;
                
                foreach (var modelName in availableModels)
                {
                    int retryDelay = 2000; // Reset delay for new model

                    for (int i = 0; i <= maxRetriesPerModel; i++)
                    {
                        var requestBody = new
                        {
                            model = modelName, 
                            messages = conversationHistory,
                            tools = openAiTools,
                            tool_choice = "auto"
                        };

                        string jsonBody = Newtonsoft.Json.JsonConvert.SerializeObject(requestBody);

                        var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
                        
                        var response = await client.PostAsync("https://api.groq.com/openai/v1/chat/completions", content);
                        string responseString = await response.Content.ReadAsStringAsync();

                        if (response.IsSuccessStatusCode)
                        {
                            dynamic jsonResponse = Newtonsoft.Json.JsonConvert.DeserializeObject(responseString);
                            var choice = jsonResponse.choices[0];
                            var message = choice.message;

                            conversationHistory.Add(message); 

                            if (message.tool_calls != null)
                            {
                                StringBuilder toolOutputs = new StringBuilder();
                                foreach (var toolCall in message.tool_calls)
                                {
                                    string functionName = toolCall.function.name;
                                    string arguments = toolCall.function.arguments;
                                    var args = Newtonsoft.Json.JsonConvert.DeserializeObject<System.Collections.Generic.Dictionary<string, object>>(arguments);

                                    string result = toolExecutor.ExecuteTool(functionName, args);
                                    toolOutputs.AppendLine(result);
                                    
                                    conversationHistory.Add(new { 
                                        role = "tool", 
                                        tool_call_id = toolCall.id, 
                                        name = functionName, 
                                        content = result 
                                    });
                                }
                                return toolOutputs.ToString();
                            }
                            else
                            {
                                return message.content;
                            }
                        }
                        else if ((int)response.StatusCode == 429)
                        {
                            // If this was the last retry for this model, break to next model
                            if (i == maxRetriesPerModel) 
                            { 
                                // Silent continue to next model loop
                                break; 
                            }
                            
                            // Parse "Please try again in X s"
                            int waitTime = retryDelay;
                            try 
                            {
                                string matchStr = "Please try again in ";
                                int idx = responseString.IndexOf(matchStr);
                                if (idx != -1)
                                {
                                    int numStart = idx + matchStr.Length;
                                    int numEnd = responseString.IndexOf("s", numStart);
                                    if (numEnd > numStart)
                                    {
                                        string secStr = responseString.Substring(numStart, numEnd - numStart);
                                        double secs = double.Parse(secStr);
                                        waitTime = (int)(secs * 1000) + 1000; // Add 1s buffer
                                    }
                                }
                            }
                            catch {} 

                            if (waitTime < 1000) waitTime = 1000; 
                           
                            await Task.Delay(waitTime);
                            continue;
                        }
                        else
                        {
                            // Non-429 error, probably fatal for this request
                            return "Error from OpenAI: " + response.StatusCode + " - " + responseString;
                        }
                    }
                }
                
                return "Error: All models busy (Rate Limit Exceeded). Please wait a moment.";
            }
            catch (Exception ex)
            {
                return "Error processing message: " + ex.Message;
            }
        }

        private object ConvertToOpenAiTools(System.Collections.Generic.List<object> tools)
        {
             var list = new System.Collections.Generic.List<object>();
             foreach(dynamic t in tools)
             {
                 // Create OpenAI specific structure
                 // toolExecutor returns: { name, description, input_schema }
                 // OpenAI wants: { type: "function", function: { name, description, parameters: input_schema } }
                 
                 // Reflection is used here because 'tools' items are anonymous types
                 string name = t.GetType().GetProperty("name").GetValue(t, null);
                 string description = t.GetType().GetProperty("description").GetValue(t, null);
                 object input_schema = t.GetType().GetProperty("input_schema").GetValue(t, null);

                 list.Add(new 
                 {
                     type = "function",
                     function = new 
                     {
                         name = name,
                         description = description,
                         parameters = input_schema
                     }
                 });
             }
             return list;
        }
    }
}
