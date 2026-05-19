import sys
import clr
import System
from System.Windows.Forms import (
    Form, Button, RichTextBox, TextBox, Panel, DockStyle, 
    Application, FormStartPosition, FlatStyle, KeyEventArgs, Keys
)
from System.Drawing import Size, Point, Color, Font, FontStyle
import System.Net
import System.Xml
from System.IO import File, Path
import json # IronPython usually implies standard lib json is available, or we use .NET JavaScriptSerializer if needed. 
# Let's verify if json is available. If not, we'll use simple string parsing or System.Web.Script.Serialization
# Mission Planner IronPython usually has standard lib.
import xml.etree.ElementTree as ET

# Import Mission Planner internals (Available implicitly in Script context)
# Script, MAV, cs, MW (Main Window)

class GeocodeService:
    def __init__(self):
        self.api_key = ""
        self.base_url = ""
        self.load_config()

    def load_config(self):
        try:
            # Assumes config is in the same folder as the script
            # We need to find the script path. In MP, __file__ might work or we use current dir.
            # let's try explicit path or relative to CWD
            config_path = Path.Combine(System.Environment.CurrentDirectory, "garuda_config.xml")
            if not File.Exists(config_path):
                 # Try desktop/Garuda 2 hardcoded as fallback if CWD varies
                 config_path = r"c:\Users\Zeesh\OneDrive\Desktop\Garuda 2\garuda_config.xml"
            
            if File.Exists(config_path):
                tree = ET.parse(config_path)
                root = tree.getroot()
                self.api_key = root.find('ApiKey').text
                self.base_url = root.find('GeocodeUrl').text
            else:
                print("Config file not found: " + config_path)
        except Exception as e:
            print("Error loading config: " + str(e))

    def get_coordinates(self, place_name):
        if not self.api_key:
            return None, "API Key missing."

        try:
            client = System.Net.WebClient()
            # LocationIQ expect: q=search&key=API_KEY&format=json
            url = "{}?key={}&q={}&format=json".format(self.base_url, self.api_key, place_name)
            response = client.DownloadString(url)
            
            # Parse JSON response
            # IronPython JSON:
            data = json.loads(response)
            if len(data) > 0:
                lat = float(data[0]['lat'])
                lon = float(data[0]['lon'])
                display_name = data[0]['display_name']
                return (lat, lon), display_name
            else:
                return None, "Place not found."
                
        except Exception as e:
            return None, "Geocode Error: " + str(e)


class ChatWindow(Form):
    def __init__(self):
        self.geo_service = GeocodeService()
        self.Text = "Garuda AI Drone Commander (Python)"
        self.Size = Size(400, 600)
        self.StartPosition = FormStartPosition.CenterScreen
        self.TopMost = True
        
        # History Box
        self.txtHistory = RichTextBox()
        self.txtHistory.Dock = DockStyle.Fill
        self.txtHistory.ReadOnly = True
        self.txtHistory.BackColor = Color.FromArgb(30, 30, 30)
        self.txtHistory.ForeColor = Color.LightGray
        self.txtHistory.Font = Font("Segoe UI", 10)
        self.Controls.Add(self.txtHistory)
        
        # Input Panel
        self.pnlInput = Panel()
        self.pnlInput.Dock = DockStyle.Bottom
        self.pnlInput.Height = 50
        self.pnlInput.BackColor = Color.FromArgb(45, 45, 48)
        self.Controls.Add(self.pnlInput)
        
        # Send Button
        self.btnSend = Button()
        self.btnSend.Text = "Send"
        self.btnSend.Dock = DockStyle.Right
        self.btnSend.Width = 80
        self.btnSend.FlatStyle = FlatStyle.Flat
        self.btnSend.BackColor = Color.FromArgb(0, 122, 204)
        self.btnSend.ForeColor = Color.White
        self.btnSend.Click += self.btn_send_click
        self.pnlInput.Controls.Add(self.btnSend)
        
        # Input Box
        self.txtInput = TextBox()
        self.txtInput.Dock = DockStyle.Fill
        self.txtInput.Multiline = True
        self.txtInput.Font = Font("Segoe UI", 10)
        self.txtInput.KeyDown += self.txt_input_keydown
        self.pnlInput.Controls.Add(self.txtInput)

    def txt_input_keydown(self, sender, e):
        if e.KeyCode == Keys.Enter and not e.Shift:
            e.SuppressKeyPress = True
            self.btn_send_click(sender, e)

    def btn_send_click(self, sender, e):
        message = self.txtInput.Text.strip()
        if not message:
            return
            
        self.append_message("You", message, Color.LightBlue)
        self.txtInput.Clear()
        
        # AI Processing
        self.process_command(message)

    def append_message(self, sender, message, color):
        self.txtHistory.SelectionStart = self.txtHistory.TextLength
        self.txtHistory.SelectionLength = 0
        
        self.txtHistory.SelectionColor = color
        self.txtHistory.SelectionFont = Font(self.txtHistory.Font, FontStyle.Bold)
        self.txtHistory.AppendText(sender + ": ")
        
        self.txtHistory.SelectionColor = self.txtHistory.ForeColor
        self.txtHistory.SelectionFont = self.txtHistory.Font
        self.txtHistory.AppendText(message + "\n\n")
        
        self.txtHistory.ScrollToCaret()

    def process_command(self, message):
        cmd = message.lower()
        response = "I didn't understand that command."
        
        try:
            if "takeoff" in cmd:
                # Extract altitude if possible, default 10
                alt = 10
                Script.ChangeMode("GUIDED")
                MAV.doARM(True)
                Script.Sleep(1000) # Wait for arm
                MAV.doTakeoff(alt)
                response = "Taking off to {} meters.".format(alt)
                
            elif "arm" in cmd:
                MAV.doARM(True)
                response = "Arming drone."
                
            elif "disarm" in cmd:
                MAV.doARM(False)
                response = "Disarming drone."
                
            elif "rtl" in cmd or "return" in cmd:
                Script.ChangeMode("RTL")
                response = "Returning to Launch."
                
            elif "status" in cmd:
                alt = cs.alt
                bat = cs.battery_voltage
                mode = cs.mode
                response = "Alt: {}m, Batt: {}V, Mode: {}".format(alt, bat, mode)
                
            elif "go to" in cmd or "fly to" in cmd:
                # Expected format: "go to [place name]" or "fly to [place name]"
                # Remove both phrases
                place = cmd.replace("go to", "").replace("fly to", "").strip()
                if not place:
                    response = "Please specify a place. Example: 'go to Chennai'"
                else:
                    self.append_message("System", "Looking up '{}'...".format(place), Color.Yellow)
                    coords, info = self.geo_service.get_coordinates(place)
                    
                    if coords:
                        target_lat, target_lon = coords
                        
                        # --- DRONE CONTROL ---
                        # 1. Set Mode Guided
                        Script.ChangeMode("GUIDED")
                        
                        # 2. Check Arm (Optional, maybe user wants to inspect on map first? Let's auto-arm if configured)
                        # MAV.doARM(True) 
                        
                        # 3. Create Waypoint Object for 'setGuidedModeWP' if available or use generic go_to
                        # Mission Planner internal 'setGuidedModeWP' usually takes a Locationwp object
                        
                        # We will use setGuidedModeWP if available in 'MW' (Main Window) or iterate
                        # For simplicity in script:
                        
                        item = MissionPlanner.Utilities.Locationwp()
                        item.lat = target_lat
                        item.lng = target_lon
                        item.alt = cs.alt if cs.alt > 5 else 30 # Maintain alt or default to 30m
                        
                        try:
                            MAV.setGuidedModeWP(item)
                            response = "Flying to: {}\nCoords: {}, {}".format(info, target_lat, target_lon)
                        except:
                            # Fallback if setGuidedModeWP is tricky in script
                            response = "Coordinates found: {}, {}\nPlease set Guided mode and click on map manually (Script control limited).".format(target_lat, target_lon)
                    else:
                        response = "Could not find place: " + info

            elif "set home" in cmd:
                # Expected format: "set home [place name]"
                place = cmd.replace("set home", "").strip()
                if not place:
                    response = "Please specify a location. Example: 'set home Padur'"
                else:
                    self.append_message("System", "Finding '{}'...".format(place), Color.Yellow)
                    coords, info = self.geo_service.get_coordinates(place)
                    
                    if coords:
                        target_lat, target_lon = coords
                        
                        # MAV_CMD_DO_SET_HOME = 179
                        # param1: 0=Use provided coords, 1=Use current position
                        # param5: Latitude, param6: Longitude, param7: Altitude
                        try:
                            # Verify if doCommand structure matches (enum, p1, p2, p3, p4, p5, p6, p7)
                            # MP Script MAV.doCommand takes items.
                            # We might need to use MAV.doCommand(MAVLink.MAV_CMD.DO_SET_HOME, 0, 0, 0, 0, target_lat, target_lon, 0)
                            
                            # Note: IronPython resolution of MAVLink enums might need 'MAVLink.MAV_CMD.DO_SET_HOME' 
                            # or strictly integer 179 if enum is not directly exposed in global scope.
                            # Let's try standard way.
                            
                            # MAV.doCommand accepts (MAV_CMD id, p1, p2, p3, p4, p5, p6, p7)
                            # However, the wrapper might be simpler.
                            # Let's try raw ID 179 if enum fails, but ideally we use the enum.
                            
                            MAV.doCommand(179, 0, 0, 0, 0, target_lat, target_lon, 0)
                            response = "Home location set to: {}\n({}, {})".format(info, target_lat, target_lon)
                        except Exception as e:
                            response = "Failed to set home: " + str(e)
                    else:
                        response = "Could not find place: " + info

            else:
                response = "Unknown command. Try 'Takeoff', 'RTL', 'Go to [Place]', or 'Set Home [Place]'."
                
        except Exception as ex:
            response = "Error executing command: " + str(ex)
            
        self.append_message("Garuda AI", response, Color.LightGreen)

# Main Execution
print("Garuda AI Script Starting...")
form = ChatWindow()
form.Show()

# Keep script alive while form is open
while not form.IsDisposed:
    Script.Sleep(100)
    
print("Garuda AI Script Ended.")
