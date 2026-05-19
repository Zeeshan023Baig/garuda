using System;
using System.Collections.Generic;
using MissionPlanner;
using MissionPlanner.Plugin;
using MissionPlanner.Utilities;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class McpToolExecutor
    {
        private PluginHost host;
        private string _lastErrorReason = "No error recorded.";
        private FlightControlService _flightService;

        public McpToolExecutor(PluginHost host)
        {
            this.host = host;
            this._flightService = new FlightControlService();
        }

        private void RecordError(string reason)
        {
            string droneMsg = "";
            try { droneMsg = MainV2.comPort.MAV.cs.message; } catch { }
            _lastErrorReason = string.Format("{0} (Last Drone Message: {1})", reason, droneMsg);
        }

        private bool CheckSafety(double lat, double lon, float alt, out string error)
        {
            return _flightService.CheckSafety(lat, lon, alt, out error);
        }

        private string ConfigureSafety(float maxAlt, float maxDist)
        {
            _flightService.ConfigureSafety(maxAlt, maxDist);
            return string.Format("Safety Limits Updated: Max Alt = {0}m, Max Dist = {1}m.", maxAlt, maxDist);
        }

        private string SetSpeed(float speed)
        {
            try
            {
                // MAV_CMD_DO_CHANGE_SPEED = 178
                // param1: Speed type (0=Airspeed, 1=Ground Speed, 2=Climb Speed, 3=Descent Speed)
                // param2: Speed (m/s)
                // param3: Throttle (%, -1 indicates no change)
                bool success = MainV2.comPort.doCommand(MAVLink.MAV_CMD.DO_CHANGE_SPEED, 1, speed, -1, 0, 0, 0, 0);
                return success ? string.Format("Ground speed set to {0} m/s.", speed) : "Failed to set speed.";
            }
            catch (Exception ex)
            {
                 return "SetSpeed Error: " + ex.Message;
            }
        }

        public string ExecuteTool(string toolName, Dictionary<string, object> args)
        {
            try
            {
                switch (toolName)
                {
                    case "arm_drone":
                        return ArmDrone();
                    case "disarm_drone":
                        return DisarmDrone();
                    case "takeoff":
                        float alt = Convert.ToSingle(args["altitude"]);
                        return Takeoff(alt);
                    case "set_mode":
                        string mode = args["mode"].ToString();
                        return SetMode(mode);
                    case "get_status":
                        return GetStatus();
                    case "land":
                        return Land();
                    case "go_to":
                        double lat = Convert.ToDouble(args["lat"]);
                        double lon = Convert.ToDouble(args["lon"]);
                        float currentAlt = MainV2.comPort.MAV.cs.alt;
                        float gotoAlt;
                        
                        if (args.ContainsKey("alt"))
                        {
                            gotoAlt = Convert.ToSingle(args["alt"]);
                        }
                        else
                        {
                            // If current alt is low (on ground), default to 20m. Otherwise maintain current.
                            gotoAlt = (currentAlt < 5.0f) ? 20.0f : currentAlt;
                        }

                        return GoTo(lat, lon, gotoAlt);
                    case "fly_relative":
                        float n = Convert.ToSingle(args["north"]);
                        float e = Convert.ToSingle(args["east"]);
                        float a = args.ContainsKey("alt") ? Convert.ToSingle(args["alt"]) : 0;
                        return FlyRelative(n, e, a);
                    case "return_to_launch":
                        return ReturnToLaunch();
                    case "circle":
                        float radius = args.ContainsKey("radius") ? Convert.ToSingle(args["radius"]) : 10f;
                        float cAlt = args.ContainsKey("alt") ? Convert.ToSingle(args["alt"]) : MainV2.comPort.MAV.cs.alt;
                        return _flightService.Circle(radius, cAlt);
                    case "fly_square":
                        float size = args.ContainsKey("size") ? Convert.ToSingle(args["size"]) : 20f;
                        float sqAlt = args.ContainsKey("alt") ? Convert.ToSingle(args["alt"]) : MainV2.comPort.MAV.cs.alt;
                        return _flightService.FlySquare(size, sqAlt);
                    case "configure_safety":
                        float safeAlt = Convert.ToSingle(args["max_alt"]);
                        float safeDist = Convert.ToSingle(args["max_dist"]);
                        return ConfigureSafety(safeAlt, safeDist);
                    case "set_speed":
                        float spd = Convert.ToSingle(args["speed"]);
                        return SetSpeed(spd);
                    case "explain_failure":
                        return ExplainFailure();
                    case "survey_grid":
                        float width = Convert.ToSingle(args["width"]);
                        float height = Convert.ToSingle(args["height"]);
                        float spacing = args.ContainsKey("spacing") ? Convert.ToSingle(args["spacing"]) : 10f;
                        float svAlt = Convert.ToSingle(args["altitude"]);
                        return SurveyGrid(width, height, spacing, svAlt);
                    case "scan_facade":
                        float fWidth = Convert.ToSingle(args["width"]);
                        float fHeight = Convert.ToSingle(args["height"]);
                        float fStep = Convert.ToSingle(args["step"]);
                        float fMinAlt = Convert.ToSingle(args["min_alt"]);
                        float fHeading = args.ContainsKey("heading") ? Convert.ToSingle(args["heading"]) : (float)MainV2.comPort.MAV.cs.yaw;
                        return ScanFacade(fWidth, fHeight, fStep, fMinAlt, fHeading);
                    case "follow_me":
                         float fmAlt = args.ContainsKey("altitude") ? Convert.ToSingle(args["altitude"]) : MainV2.comPort.MAV.cs.alt;
                         return FollowMe(fmAlt);
                    case "stop_following":
                         return StopFollowing();
                    case "yaw_to":
                         float yHeading = Convert.ToSingle(args["heading"]);
                         return SetYaw(yHeading);
                    case "set_geofence":
                        // Args "points" is expected to be a List of objects or JSON array
                        // We need to deserialize it safely. 
                        // Assuming args["points"] comes as a JArray or similar generic list structure from the deserializer
                        // Manual parsing might be needed depending on how the Dictionary is populated
                        return SetGeofence(args["points"]);
                    case "lookup_location":
                        string placeName = args["place_name"].ToString();
                        return LookupLocation(placeName);
                    default:
                        return string.Format("Error: Unknown tool {0}", toolName);
                }
            }
            catch (Exception ex)
            {
                return string.Format("Error executing {0}: {1}", toolName, ex.Message);
            }
        }



        public List<object> GetTools()
        {
            return new List<object>
            {
                new {
                    name = "arm_drone",
                    description = "Arm motors.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "disarm_drone",
                    description = "Disarm motors.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "takeoff",
                    description = "Takeoff to altitude (m).",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            altitude = new { type = "number", description = "Alt (m)" }
                        },
                        required = new[] { "altitude" }
                    }
                },
                new {
                    name = "set_mode",
                    description = "Set mode (GUIDED, LOITER, RTL, LAND, AUTO).",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            mode = new { type = "string", description = "Mode name" }
                        },
                        required = new[] { "mode" }
                    }
                },
                new {
                    name = "get_status",
                    description = "Get telemetry (Alt, Sats, Battery, Mode).",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "land",
                    description = "Land current location.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "go_to",
                    description = "Fly to GPS coords.",
                    input_schema = new { 
                        type = "object", 
                        properties = new { 
                            lat = new { type = "number", description = "Lat" },
                            lon = new { type = "number", description = "Lon" },
                            alt = new { type = "number", description = "Alt (m, opt)" }
                        },
                        required = new[] { "lat", "lon" }
                    }
                },
                new {
                    name = "fly_relative",
                    description = "Fly relative distance (m).",
                    input_schema = new { 
                        type = "object", 
                        properties = new { 
                            north = new { type = "number", description = "North (m)" },
                            east = new { type = "number", description = "East (m)" },
                            alt = new { type = "number", description = "Alt change (m)" }
                        },
                        required = new[] { "north", "east" }
                    }
                },
                new {
                    name = "return_to_launch",
                    description = "RTL.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "circle",
                    description = "Fly circle.",
                    input_schema = new { 
                        type = "object", 
                        properties = new { 
                            radius = new { type = "number", description = "Radius (m)" },
                            alt = new { type = "number", description = "Alt (m)" }
                        },
                        required = new[] { "radius" } 
                    }
                },
                new {
                    name = "fly_square",
                    description = "Fly square pattern.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            size = new { type = "number", description = "Side length (m)" },
                            alt = new { type = "number", description = "Alt (m)" }
                        },
                        required = new[] { "size" }
                    }
                },
                new {
                    name = "explain_failure",
                    description = "Explain last failure.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "configure_safety",
                    description = "Set safety limits.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            max_alt = new { type = "number", description = "Max Alt (m)" },
                            max_dist = new { type = "number", description = "Max Dist (m)" }
                        },
                        required = new[] { "max_alt", "max_dist" }
                    }
                },
                new {
                    name = "set_speed",
                    description = "Set ground speed (m/s).",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            speed = new { type = "number", description = "Speed (m/s)" }
                        },
                        required = new[] { "speed" }
                    }
                },
                new {
                    name = "survey_grid",
                    description = "Fly survey grid.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            width = new { type = "number", description = "Width (m)" },
                            height = new { type = "number", description = "Height (m)" },
                            spacing = new { type = "number", description = "Spacing (m)" },
                            altitude = new { type = "number", description = "Alt (m)" }
                        },
                        required = new[] { "width", "height", "altitude" }
                    }
                },
                new {
                    name = "scan_facade",
                    description = "Vertical wall scan.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            width = new { type = "number", description = "Width (m)" },
                            height = new { type = "number", description = "Height (m)" },
                            step = new { type = "number", description = "Step (m)" },
                            min_alt = new { type = "number", description = "Min Alt (m)" },
                            heading = new { type = "number", description = "Heading (0=N)" } 
                        },
                        required = new[] { "width", "height", "step", "min_alt" }
                    }
                },
                new {
                    name = "follow_me",
                    description = "Start Follow Me.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            altitude = new { type = "number", description = "Alt (m)" }
                        },
                        required = new string[] { }
                    }
                },
                new {
                    name = "stop_following",
                    description = "Stop Follow Me.",
                    input_schema = new { type = "object", properties = new { } }
                },
                new {
                    name = "yaw_to",
                    description = "Yaw to heading.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            heading = new { type = "number", description = "Deg (0=N)" }
                        },
                        required = new [] { "heading" }
                    }
                },
                new {
                    name = "set_geofence",
                    description = "Set polygon geofence.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            points = new { 
                                type = "array", 
                                description = "Points [{lat,lon}]",
                                items = new {
                                    type = "object",
                                    properties = new {
                                        lat = new { type = "number" },
                                        lon = new { type = "number" }
                                    },
                                    required = new [] { "lat", "lon" }
                                }
                            }
                        },
                        required = new [] { "points" }
                    }
                },
                new {
                    name = "lookup_location",
                    description = "Find GPS for place.",
                    input_schema = new {
                        type = "object",
                        properties = new {
                            place_name = new { type = "string", description = "Name" }
                        },
                        required = new [] { "place_name" }
                    }
                }
            };
        }

        // --- Implementation Methods ---

        private string ArmDrone()
        {
            string result = _flightService.ArmDrone();
            if (result.StartsWith("Failed") || result.StartsWith("Error")) RecordError(result);
            return result;
        }

        private string DisarmDrone()
        {
            string result = _flightService.DisarmDrone();
            if (result.StartsWith("Failed") || result.StartsWith("Error")) RecordError(result);
            return result;
        }

        private string Takeoff(float altitude)
        {
             return _flightService.Takeoff(altitude);
        }

        private string SetMode(string modeName)
        {
             return _flightService.SetMode(modeName);
        }

        private string GetStatus()
        {
            var port = MainV2.comPort;
            return string.Format("Alt: {0}, Satellites: {1}, Battery: {2}V, Mode: {3}", port.MAV.cs.alt, port.MAV.cs.satcount, port.MAV.cs.battery_voltage, port.MAV.cs.mode);
        }

        private string Land()
        {
            try { MainV2.comPort.setMode("LAND"); return "Landing initiated."; } catch (Exception ex) { return "Land Error: " + ex.Message; }
        }

        private string GoTo(double lat, double lon, float alt)
        {
             // Simple delegation? GoTo logic was specific (CreateWP, CheckSafety)
             // We don't have a simple "GoTo" in FlightService yet, only FlyPattern.
             // We should add GoTo to service or use FlyPattern with 1 point.
             // Let's use FlyPattern with 1 point for now.
             string safetyError;
             if (!_flightService.CheckSafety(lat, lon, alt, out safetyError)) return safetyError;
             
             // Auto-Speed for Long Distance
             double currLat = MainV2.comPort.MAV.cs.lat;
             double currLon = MainV2.comPort.MAV.cs.lng;
             double dist = FlightControlService.GetDistance(currLat, currLon, lat, lon);
             
             string speedMsg = "";
             if (dist > 1000)
             {
                 SetSpeed(25.0f);
                 speedMsg = " (Speed set to 25m/s for long distance)";
             }

             List<Locationwp> wps = new List<Locationwp>();
             wps.Add(FlightControlService.CreateWP(lat, lon, alt));
             System.Threading.Tasks.Task.Run(() => _flightService.FlyPattern(wps));
             return string.Format("Flying to {0}, {1} at {2}m{3}", lat, lon, alt, speedMsg);
        }

         private string FlyRelative(float north, float east, float altChange)
        {
             // Calculate target and use GoTo
             var current = MainV2.comPort.MAV.cs;
             double latDiff = north / 111111.0;
             double lonDiff = east / (111111.0 * Math.Cos(current.lat * Math.PI / 180.0));
             return GoTo(current.lat + latDiff, current.lng + lonDiff, current.alt + altChange);
        }

        private string ReturnToLaunch()
        {
            MainV2.comPort.setMode("RTL");
            return "RTL initiated.";
        }



        private string ExplainFailure()
        {
            string reason = _lastErrorReason;
            _lastErrorReason = "No error recorded since last check.";
            return reason;
        }
        private string SurveyGrid(float width, float height, float spacing, float alt)
        {
            try
            {
                if (MainV2.comPort.MAV.cs.lat == 0 && MainV2.comPort.MAV.cs.lng == 0)
                    return "Error: No GPS Lock.";

                double startLat = MainV2.comPort.MAV.cs.lat;
                double startLon = MainV2.comPort.MAV.cs.lng;

                // Safety Check (Check furthest point approx)
                string safetyError;
                // Furthest point is approximately start + height + width
                // Just checking start + height/width to be safe
                double mToDegLat = 0.000008983;
                if (!CheckSafety(startLat + (height * mToDegLat), startLon + (width * mToDegLat), alt, out safetyError)) return safetyError;

                // Generate Grid
                List<Locationwp> wps = SurveyService.GenerateGrid(startLat, startLon, width, height, spacing, alt);
                
                if (wps.Count == 0) return "Error: Grid generation produced 0 waypoints.";

                if (wps.Count == 0) return "Error: Grid generation produced 0 waypoints.";

                System.Threading.Tasks.Task.Run(() => _flightService.FlyPattern(wps));
                
                return string.Format("Survey Grid Started (Size: {0}x{1}m, Legs: {2}, Alt: {3}m)", width, height, wps.Count / 2, alt);
            }
            catch (Exception ex)
            {
                RecordError("Survey Grid Error: " + ex.Message);
                return "Survey Grid Error: " + ex.Message;
            }
        }

        private string ScanFacade(float width, float height, float step, float minAlt, float heading)
        {
             try
            {
                if (MainV2.comPort.MAV.cs.lat == 0 && MainV2.comPort.MAV.cs.lng == 0)
                    return "Error: No GPS Lock.";

                double startLat = MainV2.comPort.MAV.cs.lat;
                double startLon = MainV2.comPort.MAV.cs.lng;

                // Checking safety for max altitude
                string safetyError;
                if (!CheckSafety(startLat, startLon, minAlt + height, out safetyError)) return safetyError;

                // Generate Grid
                List<Locationwp> wps = VerticalScanService.GenerateVerticalGrid(startLat, startLon, heading, width, height, step, minAlt);
                
                if (wps.Count == 0) return "Error: Vertical Scan produced 0 waypoints.";

                System.Threading.Tasks.Task.Run(() => _flightService.FlyPattern(wps));
                
                return string.Format("Vertical Facade Scan Started (Width: {0}m, Height: {1}m, Step: {2}m)", width, height, step);
            }
            catch (Exception ex)
            {
                RecordError("Verify Scan Error: " + ex.Message);
                return "Verify Scan Error: " + ex.Message;
            }
        }

        private string FollowMe(float altitude)
        {
            return _flightService.StartFollowMe(altitude);
        }

        private string StopFollowing()
        {
            return _flightService.StopFollowMe();
        }

        private string SetYaw(float heading)
        {
            return _flightService.SetYaw(heading);
        }

        private string SetGeofence(object pointsObj)
        {
            try
            {
                // We need to carefully handle the dynamic type of pointsObj
                // It typically comes from a JSON deserializer (like NewtonSoft JArray)
                // But since we are using object, we'll try to walk through it.
                // Assuming it might be a List<Dictionary<string, object>> or similar if manually parsed,
                // or a JArray. 
                
                // Hacky manual parsing if it's a generic list of objects
                List<Locationwp> poly = new List<Locationwp>();

                System.Collections.IEnumerable list = pointsObj as System.Collections.IEnumerable;
                if (list == null) return "Error: 'points' is not a list/array.";

                foreach (var item in list)
                {
                    // Item could be a Dictionary or JObject
                    // Reflection/Dynamic is risky but flexible
                    // Let's assume it was deserialized to Dictionary<string,object> by the JSON parser
                    
                    double pLat = 0, pLon = 0;
                    
                    Dictionary<string, object> dict = item as Dictionary<string, object>;
                    if (dict != null)
                    {
                        if (dict.ContainsKey("lat")) pLat = Convert.ToDouble(dict["lat"]);
                        if (dict.ContainsKey("lon")) pLon = Convert.ToDouble(dict["lon"]);
                    }
                    else
                    {
                        // Try dynamic access if it's a JObject wrapper we don't reference directly
                        dynamic dItem = item;
                        pLat = (double)dItem.lat;
                        pLon = (double)dItem.lon;
                    }

                    if (pLat != 0 || pLon != 0) 
                        poly.Add(FlightControlService.CreateWP(pLat, pLon, 0));
                }

                return _flightService.SetGeofence(poly);
            }
            catch (Exception ex)
            {
                return "SetGeofence Error: " + ex.Message + ". Ensure points is [{lat: x, lon: y}, ...]";
            }
        }

        private string LookupLocation(string placeName)
        {
            try
            {
                // Path to config - hardcoded for this specific user setup as fallback
                string configPath = @"c:\Users\Zeesh\OneDrive\Desktop\Garuda 2\garuda_config.xml";
                
                if (!System.IO.File.Exists(configPath))
                    return "Error: Config file not found at " + configPath;

                string apiKey = "";
                string baseUrl = "";

                // Simple XML extraction
                string xmlContent = System.IO.File.ReadAllText(configPath);
                
                int keyStart = xmlContent.IndexOf("<ApiKey>") + "<ApiKey>".Length;
                int keyEnd = xmlContent.IndexOf("</ApiKey>");
                if (keyStart > 8 && keyEnd > keyStart)
                     apiKey = xmlContent.Substring(keyStart, keyEnd - keyStart);

                int urlStart = xmlContent.IndexOf("<GeocodeUrl>") + "<GeocodeUrl>".Length;
                int urlEnd = xmlContent.IndexOf("</GeocodeUrl>");
                 if (urlStart > 12 && urlEnd > urlStart)
                     baseUrl = xmlContent.Substring(urlStart, urlEnd - urlStart);

                if (string.IsNullOrEmpty(apiKey)) return "Error: API Key not found in config.";

                using (System.Net.WebClient client = new System.Net.WebClient())
                {
                    string url = string.Format("{0}?key={1}&q={2}&format=json", baseUrl, apiKey, System.Uri.EscapeDataString(placeName));
                    string response = client.DownloadString(url);

                    // Robust-ish JSON parsing without extra libs
                    // Looking for "lat":"12.345" and "lon":"80.567"
                    // The response is an array [...], we take the first match.
                    
                    if (!response.Contains("\"lat\"")) return "Place not found.";

                    string latVal = ExtractJsonValue(response, "lat");
                    string lonVal = ExtractJsonValue(response, "lon");
                    string dispVal = ExtractJsonValue(response, "display_name"); // might contain escaped chars, keeping it simple

                    if (!string.IsNullOrEmpty(latVal) && !string.IsNullOrEmpty(lonVal))
                    {
                        // Return the dispVal (Actual found name) instead of request name
                        return string.Format("Found '{0}' at Lat: {1}, Lon: {2}", dispVal, latVal, lonVal);
                    }
                }
                
                return "Could not parse coordinates from response.";
            }
            catch (Exception ex)
            {
                return "Lookup Error: " + ex.Message;
            }
        }

        private string ExtractJsonValue(string json, string key)
        {
            // Simple string finder: "key":"value" or "key": "value"
            string keyPat = "\"" + key + "\"";
            int start = json.IndexOf(keyPat);
            if (start == -1) return "";
            
            start = json.IndexOf(":", start) + 1;
            int valStart = json.IndexOf("\"", start) + 1;
            int valEnd = json.IndexOf("\"", valStart);
            
            if (valStart > 0 && valEnd > valStart)
            {
                return json.Substring(valStart, valEnd - valStart);
            }
            return "";
        }
    }
}
