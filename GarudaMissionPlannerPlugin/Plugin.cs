using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using MissionPlanner.Plugin;

namespace GarudaMissionPlannerPlugin
{
    public class Plugin : MissionPlanner.Plugin.Plugin
    {
        public override string Name { get { return "Garuda AI Chatbot"; } }
        public override string Version { get { return "1.1"; } }
        public override string Author { get { return "Garuda Aerospace"; } }

        private ToolStripMenuItem menuItem;
        private ChatBox chatBox;
        private Mcp.McpServer mcpServer; // MCP Server instance

        // Log Path in the Workspace (Garuda 2 folder) to ensure we can read it
        private string LogPath = @"C:\Users\Zeesh\OneDrive\Desktop\Garuda 2\plugin_v5_log.txt";

        public override bool Init()
        {
            try
            {
               File.WriteAllText(LogPath, "Init() Called\n");
               
               bool alreadyShown = false;
               try { alreadyShown = Host.MainForm.Visible; } catch {}

               if (alreadyShown)
               {
                   File.AppendAllText(LogPath, "Form already visible, starting immediately\n");
                   Task.Run(() => InitializeAsync());
               }
               else
               {
                   File.AppendAllText(LogPath, "Waiting for Form.Shown\n");
                   Host.MainForm.Shown += (s, e) => 
                   {
                       Task.Run(() => InitializeAsync());
                   };
               }
               
               return true;
            }
            catch (Exception ex)
            {
               MessageBox.Show("Init Fatal: " + ex.Message);
               return false;
            }
        }

        private void InitializeAsync()
        {
            try
            {
                File.AppendAllText(LogPath, "InitializeAsync Started on Background Thread\n");

                // 1. Setup UI (Must be done on UI Thread)
                Host.MainForm.Invoke((MethodInvoker)delegate 
                {
                    try 
                    {
                        var mainForm = Host.MainForm;
                        var mainMenu = mainForm.MainMenuStrip;
                        
                        menuItem = new ToolStripMenuItem("Garuda AI Chat");
                        menuItem.Click += MenuItem_Click;

                        if (mainMenu != null)
                        {
                            var pluginMenu = mainMenu.Items["Plugins"] as ToolStripMenuItem; 
                            if (pluginMenu != null) pluginMenu.DropDownItems.Add(menuItem);
                            else mainMenu.Items.Add(menuItem);
                        }
                        File.AppendAllText(LogPath, "Menu Item Added\n");
                        
                        // Auto-Open Chat (Optional - uncomment if desired, but let's be safe first)
                        // MenuItem_Click(null, null); 
                    }
                    catch(Exception ex) 
                    {
                        File.AppendAllText(LogPath, "UI Init Failed: " + ex.Message + "\n");
                    }
                });

                // 2. Start MCP Server (Safely)
                try 
                {
                    File.AppendAllText(LogPath, "Starting MCP Server...\n");
                    mcpServer = new Mcp.McpServer(Host);
                    mcpServer.Start();
                    File.AppendAllText(LogPath, "MCP Server Started\n");
                    
                    // Show success popup on UI thread
                    Host.MainForm.Invoke((MethodInvoker)delegate {
                        MessageBox.Show("Garuda V5 Loaded!\nMCP: Port 12345 (Ready)\nChat: Ready");
                    });
                }
                catch (Exception ex)
                {
                    File.AppendAllText(LogPath, "MCP Start Failed: " + ex.ToString() + "\n");
                    Host.MainForm.Invoke((MethodInvoker)delegate {
                         MessageBox.Show("MCP Start Failed (See Log): " + ex.Message);
                    });
                }
            }
            catch (Exception ex)
            {
                File.AppendAllText(LogPath, "Fatal Async Error: " + ex.ToString() + "\n");
            }
        }

        public override bool Loaded()
        {
             return true;
        }

        public override bool Loop()
        {
            return true;
        }

        public override bool Exit()
        {
            if (mcpServer != null) mcpServer.Stop();
            return true;
        }

        private void MenuItem_Click(object sender, EventArgs e)
        {
            // Ensure UI thread
            if (Host.MainForm.InvokeRequired)
            {
                 Host.MainForm.Invoke((MethodInvoker)delegate { MenuItem_Click(sender, e); });
                 return;
            }

            if (chatBox == null || chatBox.IsDisposed)
            {
                chatBox = new ChatBox(Host); // Pass Host to access MP internals
                chatBox.Show(Host.MainForm); // Show as modeless
            }
            else
            {
                chatBox.BringToFront();
                chatBox.Show();
            }
        }
    }
}
