using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using MissionPlanner.Plugin;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class McpServer
    {
        private HttpListener _listener;
        private Thread _listenerThread;
        private bool _running;
        private McpToolExecutor _toolExecutor;
        private Dictionary<string, HttpListenerContext> _clients = new Dictionary<string, HttpListenerContext>();
        private JavaScriptSerializer _json = new JavaScriptSerializer();

        public McpServer(PluginHost host)
        {
            _toolExecutor = new McpToolExecutor(host);
        }

        public void Start()
        {
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add("http://127.0.0.1:12345/");
                _listener.Start();
                _running = true;
                _listenerThread = new Thread(ListenLoop);
                _listenerThread.IsBackground = true;
                _listenerThread.Start();
                
                // Log success
                string msg = string.Format("[{0}] MCP Server Started on 127.0.0.1:12345", DateTime.Now);
                File.WriteAllText(@"C:\Users\Zeesh\OneDrive\Desktop\Garuda 2\mcp_debug.txt", msg);
                System.Windows.Forms.MessageBox.Show("MCP Server Running on 12345!");
            }
            catch (Exception ex)
            {
                // Handle port conflict or other errors
                File.WriteAllText(@"C:\Users\Zeesh\OneDrive\Desktop\Garuda 2\mcp_debug.txt", "MCP Start Error: " + ex.ToString());
                System.Windows.Forms.MessageBox.Show("MCP Server Failed to Start: " + ex.Message);
            }
        }

        public void Stop()
        {
            _running = false;
            if (_listener != null)
            {
                _listener.Stop();
                _listener.Close();
            }
        }

        private void ListenLoop()
        {
            while (_running && _listener.IsListening)
            {
                try
                {
                    var context = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem((o) => HandleRequest(context));
                }
                catch { }
            }
        }

        private void HandleRequest(HttpListenerContext context)
        {
            try 
            {
                // GLOBAL CORS HEADERS
                context.Response.AddHeader("Access-Control-Allow-Origin", "*");
                context.Response.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                context.Response.AddHeader("Access-Control-Allow-Headers", "Content-Type, Cache-Control");

                if (context.Request.HttpMethod == "OPTIONS")
                {
                    context.Response.StatusCode = 200;
                    context.Response.Close();
                    return;
                }

                string path = context.Request.Url.AbsolutePath;

                if (path == "/sse")
                {
                    HandleSse(context);
                }
                else if (path == "/messages")
                {
                    HandleMessage(context);
                }
                else
                {
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Req Error: " + ex.Message);
            }
        }

        private void HandleSse(HttpListenerContext context)
        {
            string sessionId = Guid.NewGuid().ToString();
            
            // Set headers for SSE
            context.Response.AddHeader("Content-Type", "text/event-stream");
            context.Response.AddHeader("Cache-Control", "no-cache");
            context.Response.AddHeader("Connection", "keep-alive");
            context.Response.AddHeader("Access-Control-Allow-Origin", "*");

            // Initial Endpoint Event
            string endpointEvent = string.Format("event: endpoint\ndata: /messages?sessionId={0}\n\n", sessionId);
            byte[] bytes = Encoding.UTF8.GetBytes(endpointEvent);
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.OutputStream.Flush();

            lock (_clients)
            {
                _clients[sessionId] = context;
            }

            // Keep connection alive
            // In a real implementation we would have a way to detect disconnects gracefully
            // For now, we trust the client or wait until write fails
        }

        private void HandleMessage(HttpListenerContext context)
        {
            // Validating Session
            string sessionId = context.Request.QueryString["sessionId"];
            if (string.IsNullOrEmpty(sessionId))
            {
                context.Response.StatusCode = 400; // Bad Request
                context.Response.Close();
                return;
            }

            // Read Body
            string body;
            using (var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding))
            {
                body = reader.ReadToEnd();
            }

            // Respond 202 Accepted immediately
            context.Response.StatusCode = 202;
            context.Response.Close();

            // Process Logic asynchronously
            ThreadPool.QueueUserWorkItem((o) => ProcessJsonRpc(sessionId, body));
        }

        private void ProcessJsonRpc(string sessionId, string jsonBody)
        {
             try
             {
                 dynamic request = _json.Deserialize<object>(jsonBody);
                 string method = request["method"];
                 object id = request["id"];
                 object result = null;

                 if (method == "tools/list")
                 {
                     result = new { tools = _toolExecutor.GetTools() };
                 }
                 else if (method == "tools/call")
                 {
                     var parameters = request["params"];
                     string toolName = parameters["name"];
                     var args = parameters["arguments"] as Dictionary<string, object>;
                     
                     string toolResult = _toolExecutor.ExecuteTool(toolName, args);
                     result = new { content = new[] { new { type = "text", text = toolResult } } };
                 }
                 else if (method == "initialize") 
                 {
                     result = new { 
                        protocolVersion = "2024-11-05", 
                        serverInfo = new { name = "Garuda Mission Planner", version = "1.0" },
                        capabilities = new { tools = new { listChanged = false } }
                     };
                 }
                 else
                 {
                     // Unknown method or notifications
                     return; 
                 }

                 // Send Response via SSE
                 if (id != null)
                 {
                     var response = new 
                     {
                         jsonrpc = "2.0",
                         id = id,
                         result = result
                     };
                     string respJson = _json.Serialize(response);
                     SendSseMessage(sessionId, "message", respJson);
                 }
             }
             catch (Exception ex)
             {
                 // Send Error?
             }
        }

        private void SendSseMessage(string sessionId, string eventName, string data)
        {
            HttpListenerContext clientCtx = null;
            lock (_clients)
            {
                if (!_clients.ContainsKey(sessionId)) return;
                clientCtx = _clients[sessionId];
            }

            try
            {
                string msg = string.Format("event: {0}\ndata: {1}\n\n", eventName, data);
                 byte[] bytes = Encoding.UTF8.GetBytes(msg);
                clientCtx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                clientCtx.Response.OutputStream.Flush();
            }
            catch
            {
                // Handle disconnect
                lock (_clients) { _clients.Remove(sessionId); }
            }
        }
    }
}
