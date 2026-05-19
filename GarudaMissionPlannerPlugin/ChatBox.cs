using System;
using System.Drawing;
using System.Windows.Forms;
using MissionPlanner.Plugin;

namespace GarudaMissionPlannerPlugin
{
    public class ChatBox : Form
    {
        private PluginHost host;
        private Mcp.AiClient aiClient; // Persistent client
        private RichTextBox txtHistory;
        private TextBox txtInput;
        private Button btnSend;
        private Panel pnlInput;

        public ChatBox(PluginHost host)
        {
            this.host = host;
            this.aiClient = new Mcp.AiClient(host); // Initialize once
            this.aiClient.SetApiKey(LoadApiKey());  // Load key once
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "Garuda AI Drone Commander";
            this.Size = new Size(400, 600);
            this.StartPosition = FormStartPosition.CenterScreen;

            // History Box
            txtHistory = new RichTextBox();
            txtHistory.Dock = DockStyle.Fill;
            txtHistory.ReadOnly = true;
            txtHistory.BackColor = Color.FromArgb(30, 30, 30);
            txtHistory.ForeColor = Color.LightGray;
            txtHistory.Font = new Font("Segoe UI", 10);
            this.Controls.Add(txtHistory);

            // Input Panel
            pnlInput = new Panel();
            pnlInput.Dock = DockStyle.Bottom;
            pnlInput.Height = 50;
            pnlInput.BackColor = Color.FromArgb(45, 45, 48);
            this.Controls.Add(pnlInput);

            // Send Button
            btnSend = new Button();
            btnSend.Text = "Send";
            btnSend.Dock = DockStyle.Right;
            btnSend.Width = 80;
            btnSend.FlatStyle = FlatStyle.Flat;
            btnSend.BackColor = Color.FromArgb(0, 122, 204);
            btnSend.ForeColor = Color.White;
            btnSend.Click += BtnSend_Click;
            pnlInput.Controls.Add(btnSend);

            // Input Box
            txtInput = new TextBox();
            txtInput.Dock = DockStyle.Fill;
            txtInput.Multiline = true;
            txtInput.Font = new Font("Segoe UI", 10);
            txtInput.BackColor = Color.White; // Explicitly set background
            txtInput.ForeColor = Color.Black; // Explicitly set text color
            txtInput.KeyDown += TxtInput_KeyDown;
            pnlInput.Controls.Add(txtInput);

            this.ActiveControl = txtInput; // Ensure focus starts here
        }

        private void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                BtnSend_Click(sender, e);
            }
        }

        private async void BtnSend_Click(object sender, EventArgs e)
        {
            string message = txtInput.Text.Trim();
            if (string.IsNullOrEmpty(message)) return;

            AppendMessage("You", message, Color.LightBlue);
            txtInput.Clear();

            // Handle API Key setting command
            if (message.StartsWith("/apikey "))
            {
                string key = message.Substring(8).Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    SaveApiKey(key);
                    AppendMessage("System", "API Key saved successfully!", Color.LightGreen);
                }
                else
                {
                    AppendMessage("System", "Invalid API Key format.", Color.Red);
                }
                return;
            }

            // Handle RAG Test command
            if (message.StartsWith("/rag_test "))
            {
                string query = message.Substring(10).Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    string result = aiClient.RagService.SearchBetter(query);
                    if (string.IsNullOrEmpty(result))
                    {
                        AppendMessage("System", "RAG Search: No matches found.", Color.Orange);
                    }
                    else
                    {
                        AppendMessage("System", "RAG Search Result:\n" + result, Color.Yellow);
                    }
                }
                else
                {
                    AppendMessage("System", "Usage: /rag_test <query>", Color.Red);
                }
                return;
            }

            // Perform AI processing
            try
            {
                 // Use persistent client
                 // aiClient.SetApiKey(LoadApiKey()); // Already set in constructor, or update here if key changes potentially
                 
                 // Show thinking
                 AppendMessage("Garuda AI", "Thinking...", Color.Gray);

                 string response = await aiClient.ProcessMessage(message);
                 
                 // Remove "Thinking..." (simplest way is strictly appending for now, but in a real app we'd replace the last line)
                 // For this simple demo, we just append the real response.
                 AppendMessage("Garuda AI", response, Color.LightGreen);
            }
            catch (Exception ex)
            {
                 AppendMessage("System", "Error: " + ex.Message, Color.Red);
            }
        }

        private void SaveApiKey(string key)
        {
            try
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "garuda_config.txt");
                System.IO.File.WriteAllText(path, key);
            }
            catch { }
        }

        private string LoadApiKey()
        {
            try
            {
                string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "garuda_config.txt");
                if (System.IO.File.Exists(path))
                {
                    return System.IO.File.ReadAllText(path).Trim();
                }
            }
            catch { }
            // Fallback to the key provided by user
            return "YOUR_API_KEY_HERE";
        }

        private void AppendMessage(string sender, string message, Color color)
        {
            if (txtHistory.InvokeRequired)
            {
                txtHistory.Invoke(new Action(() => AppendMessage(sender, message, color)));
                return;
            }

            txtHistory.SelectionStart = txtHistory.TextLength;
            txtHistory.SelectionLength = 0;

            txtHistory.SelectionColor = color;
            txtHistory.SelectionFont = new Font(txtHistory.Font, FontStyle.Bold);
            txtHistory.AppendText(string.Format("{0}: ", sender));

            txtHistory.SelectionColor = txtHistory.ForeColor;
            txtHistory.SelectionFont = txtHistory.Font;
            txtHistory.AppendText(string.Format("{0}\n\n", message));

            txtHistory.ScrollToCaret();
        }
    }
}
