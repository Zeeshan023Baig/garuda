using System;
using System.Collections.Generic;
using MissionPlanner;
using MissionPlanner.Utilities;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class FlightControlService
    {
        private float _maxAltitude = 50.0f;
        private float _maxDistanceFromHome = 999999.0f;
        private System.Threading.CancellationTokenSource _followMeCts;
        private List<Locationwp> _geofencePolygon = null;

        public FlightControlService()
        {
        }


        public void ConfigureSafety(float maxAlt, float maxDist)
        {
            _maxAltitude = maxAlt;
            _maxDistanceFromHome = maxDist;
        }

        public bool CheckSafety(double lat, double lon, float alt, out string error)
        {
            error = "";
            if (alt > _maxAltitude)
            {
                error = string.Format("Safety Violation: Target altitude {0}m exceeds limit of {1}m.", alt, _maxAltitude);
                return false;
            }

            if (MainV2.comPort.MAV.cs.HomeLocation.Lat != 0 || MainV2.comPort.MAV.cs.HomeLocation.Lng != 0)
            {
                double distHome = GetDistance(lat, lon, MainV2.comPort.MAV.cs.HomeLocation.Lat, MainV2.comPort.MAV.cs.HomeLocation.Lng);
                if (distHome > _maxDistanceFromHome)
                {
                    error = string.Format("Safety Violation: Target distance {0:F1}m from Home exceeds limit of {1}m.", distHome, _maxDistanceFromHome);
                    return false;
                }
            }

            if (_geofencePolygon != null && _geofencePolygon.Count >= 3)
            {
                if (!IsPointInPolygon(lat, lon, _geofencePolygon))
                {
                    error = "Safety Violation: Target Location is outside the active Geofence Polygon.";
                    return false;
                }
            }

            return true;
        }

        public string SetYaw(float heading)
        {
            try
            {
                // MAV_CMD_CONDITION_YAW = 115
                // param1: Target angle (0-360)
                // param2: Angular speed (deg/sec)
                // param3: Direction (-1: ccw, 1: cw)
                // param4: Relative (1: relative, 0: absolute)
                bool success = MainV2.comPort.doCommand(MAVLink.MAV_CMD.CONDITION_YAW, heading, 0, 0, 0, 0, 0, 0);
                return success ? string.Format("Yaw set to {0} degrees.", heading) : "Failed to set yaw.";
            }
            catch (Exception ex)
            {
                return "SetYaw Error: " + ex.Message;
            }
        }

        public string SetGeofence(List<Locationwp> points)
        {
            if (points == null || points.Count < 3)
                return "Error: Geofence must have at least 3 points.";
            
            _geofencePolygon = points;
            return string.Format("Geofence set with {0} points. All future commands must be within this boundary.", points.Count);
        }

        private bool IsPointInPolygon(double lat, double lon, List<Locationwp> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                if (((polygon[i].lat > lat) != (polygon[j].lat > lat)) &&
                    (lon < (polygon[j].lng - polygon[i].lng) * (lat - polygon[i].lat) / (polygon[j].lat - polygon[i].lat) + polygon[i].lng))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        public string ArmDrone()
        {
            try
            {
                bool success = MainV2.comPort.doARM(true);
                if (success) return "Drone armed successfully.";

                // If failed, try to get the last message from the drone (PreArm checks)
                string lastMsg = "";
                try { lastMsg = MainV2.comPort.MAV.cs.message; } catch { }
                
                return string.Format("Failed to arm drone. Reason: {0}", string.IsNullOrEmpty(lastMsg) ? "Unknown (Check HUD)" : lastMsg);
            }
            catch (Exception ex)
            {
                 return "Arm Error: " + ex.Message;
            }
        }

        public string DisarmDrone()
        {
            try
            {
                bool success = MainV2.comPort.doARM(false);
                return success ? "Drone disarmed successfully." : "Failed to disarm drone.";
            }
            catch (Exception ex)
            {
                return "Disarm Error: " + ex.Message;
            }
        }

        public string Takeoff(float altitude)
        {
            string safetyError;
            if (!CheckSafety(MainV2.comPort.MAV.cs.lat, MainV2.comPort.MAV.cs.lng, altitude, out safetyError))
                return safetyError;

            MainV2.comPort.setMode("GUIDED");
            
            if (!MainV2.comPort.MAV.cs.armed)
            {
                if (!MainV2.comPort.doARM(true)) return "Failed to arm drone. Takeoff aborted.";
                System.Threading.Thread.Sleep(1500);
            }

            bool success = MainV2.comPort.doCommand(MAVLink.MAV_CMD.TAKEOFF, 0, 0, 0, 0, 0, 0, altitude);
            return success ? string.Format("Takeoff to {0}m initiated.", altitude) : "Takeoff failed.";
        }

        public string SetMode(string modeName)
        {
            try
            {
                MainV2.comPort.setMode(modeName);
                return string.Format("Mode set to {0}.", modeName);
            }
            catch (Exception ex)
            {
                return string.Format("Failed to set mode: {0}", ex.Message);
            }
        }

        public void FlyPattern(List<Locationwp> wps)
        {
            try
            {
                MainV2.comPort.setMode("GUIDED");
                
                // Wait for mode to confirm
                int retries = 0;
                while (MainV2.comPort.MAV.cs.mode != "GUIDED" && retries < 10)
                {
                     MainV2.comPort.setMode("GUIDED");
                     System.Threading.Thread.Sleep(200);
                     retries++;
                }

                if (!MainV2.comPort.MAV.cs.armed) 
                {
                    MainV2.comPort.doARM(true);
                    // Wait for arm
                    retries = 0;
                    while (!MainV2.comPort.MAV.cs.armed && retries < 15)
                    {
                        if (retries % 5 == 0) MainV2.comPort.doARM(true); // Retry command
                        System.Threading.Thread.Sleep(200);
                        retries++;
                    }
                }
                
                if (!MainV2.comPort.MAV.cs.armed)
                {
                    Console.WriteLine("Error: Failed to arm drone.");
                    return;
                }

                // Auto-Takeoff if on ground
                if (MainV2.comPort.MAV.cs.alt < 2.0)
                {
                    // Takeoff to the altitude of the first waypoint, or default 20m
                    float takeoffAlt = (wps.Count > 0) ? wps[0].alt : 20.0f;
                    if (takeoffAlt < 5.0f) takeoffAlt = 20.0f; // Minimal safety

                    MainV2.comPort.doCommand(MAVLink.MAV_CMD.TAKEOFF, 0, 0, 0, 0, 0, 0, takeoffAlt);
                    
                    // Wait for altitude
                    System.DateTime toTimeout = System.DateTime.Now.AddSeconds(45);
                    while (MainV2.comPort.MAV.cs.alt < (takeoffAlt * 0.90) && System.DateTime.Now < toTimeout)
                    {
                        System.Threading.Thread.Sleep(500);
                    }
                }

                foreach (var wp in wps)
                {
                    MainV2.comPort.setGuidedModeWP(wp);
                    
                    double startDist = GetDistance(MainV2.comPort.MAV.cs.lat, MainV2.comPort.MAV.cs.lng, wp.lat, wp.lng);
                    // Dynamic timeout: Distance / 2m/s avg speed + 60s buffer
                    double timeoutSeconds = (startDist / 2.0) + 60;
                    System.DateTime timeout = System.DateTime.Now.AddSeconds(timeoutSeconds);
                    while (System.DateTime.Now < timeout)
                    {
                        double dist = GetDistance(MainV2.comPort.MAV.cs.lat, MainV2.comPort.MAV.cs.lng, wp.lat, wp.lng);
                        if (dist < 2.0) break;
                        System.Threading.Thread.Sleep(1000);
                    }
                }
                MainV2.comPort.setMode("LOITER");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Pattern Fly Error: " + ex.ToString());
            }
        }

        public static double GetDistance(double lat1, double lon1, double lat2, double lon2)
        {
             double R = 6371e3;
             double phi1 = lat1 * Math.PI / 180;
             double phi2 = lat2 * Math.PI / 180;
             double dphi = (lat2 - lat1) * Math.PI / 180;
             double dlam = (lon2 - lon1) * Math.PI / 180;
             double a = Math.Sin(dphi/2) * Math.Sin(dphi/2) + Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(dlam/2) * Math.Sin(dlam/2);
             double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1-a));
             return R * c;
        }

        public static Locationwp CreateWP(double lat, double lon, float alt)
        {
            Locationwp wp = new Locationwp();
            wp.lat = lat;
            wp.lng = lon;
            wp.alt = alt;
            wp.id = (byte)MAVLink.MAV_CMD.WAYPOINT;
            return wp;
        }

        public string FlySquare(float sideLength, float altitude)
        {
            try
            {
                if (MainV2.comPort.MAV.cs.lat == 0 && MainV2.comPort.MAV.cs.lng == 0)
                    return "Error: No GPS Lock.";

                // Calculate corners
                double startLat = MainV2.comPort.MAV.cs.lat;
                double startLon = MainV2.comPort.MAV.cs.lng;
                
                double mToDegLat = 0.000008983;
                double mToDegLon = mToDegLat / Math.Cos(startLat * Math.PI / 180.0);
                
                double dLat = sideLength * mToDegLat;
                double dLon = sideLength * mToDegLon;

                // Safety Check (Check furthest point: Start + dLat, Start + dLon)
                string safetyError;
                if (!CheckSafety(startLat + dLat, startLon + dLon, altitude, out safetyError)) return safetyError;

                // Waypoints: 
                // 1. Forward (North)
                // 2. Right (North-East)
                // 3. Back (East)
                // 4. Home (Start)
                List<Locationwp> wps = new List<Locationwp>();
                wps.Add(CreateWP(startLat + dLat, startLon, altitude)); // North
                wps.Add(CreateWP(startLat + dLat, startLon + dLon, altitude)); // NE
                wps.Add(CreateWP(startLat, startLon + dLon, altitude)); // East
                wps.Add(CreateWP(startLat, startLon, altitude)); // Home

                // Start Background Task to fly this sequence
                System.Threading.Tasks.Task.Run(() => FlyPattern(wps));

                return string.Format("Square Pattern ({0}m) Started in GUIDED Mode.", sideLength);
            }
            catch (Exception ex)
            {
                return "FlySquare Error: " + ex.Message;
            }
        }

        public string Circle(float radius, float altitude)
        {
             try
             {
                 // Use 16 points for the circle
                 int points = 16;
                 List<Locationwp> wps = new List<Locationwp>();

                 if (MainV2.comPort.MAV.cs.lat == 0 && MainV2.comPort.MAV.cs.lng == 0)
                     return "Error: No GPS Lock.";

                 double centerLat = MainV2.comPort.MAV.cs.lat;
                 double centerLon = MainV2.comPort.MAV.cs.lng;
                 
                 string safetyError;
                 // Checking a point 'radius' meters away North for safety
                 double mToDegLatCheck = 0.000008983;
                 if (!CheckSafety(centerLat + (radius * mToDegLatCheck), centerLon, altitude, out safetyError)) return safetyError;

                 double mToDegLat = 0.000008983;
                 double mToDegLon = mToDegLat / Math.Cos(centerLat * Math.PI / 180.0);

                 // Generate points
                 for (int i = 0; i < points; i++)
                 {
                     double angle = (360.0 / points) * i * Math.PI / 180.0; // Fixed double conversion
                     double rad = angle;
                     
                     // North offset = r * cos(theta)
                     // East offset = r * sin(theta)
                     double dNorth = radius * Math.Cos(rad);
                     double dEast = radius * Math.Sin(rad);
                     
                     double wpLat = centerLat + (dNorth * mToDegLat);
                     double wpLon = centerLon + (dEast * mToDegLon);
                     
                     wps.Add(CreateWP(wpLat, wpLon, altitude));
                 }
                 
                 // Add the first point again to close the loop
                 wps.Add(wps[0]);
                 
                 // Finally, return to center? 
                 // Let's add center as the very last point
                 wps.Add(CreateWP(centerLat, centerLon, altitude));

                 System.Threading.Tasks.Task.Run(() => FlyPattern(wps));

                 return string.Format("Flying Circle Pattern (Radius: {0}m, Points: {1})", radius, points);
             }
             catch (Exception ex) 
             { 
                return "Circle Error: " + ex.Message; 
             }
        }

        public string StartFollowMe(float altitude)
        {
             if (_followMeCts != null)
             {
                 return "Follow Me mode is already active.";
             }

             string safetyError;
             if (!CheckSafety(MainV2.comPort.MAV.cs.lat, MainV2.comPort.MAV.cs.lng, altitude, out safetyError))
                 return safetyError;

             _followMeCts = new System.Threading.CancellationTokenSource();
             var token = _followMeCts.Token;

             SetMode("GUIDED");
             if (!MainV2.comPort.MAV.cs.armed)
             {
                 MainV2.comPort.doARM(true);
             }

             System.Threading.Tasks.Task.Run(() => FollowMeLoop(token, altitude));

             return "Follow Me Mode Started. Drone will track GCS position.";
        }

        public string StopFollowMe()
        {
            if (_followMeCts != null)
            {
                _followMeCts.Cancel();
                _followMeCts = null;
                SetMode("LOITER");
                return "Follow Me Mode Stopped. Drone entered LOITER.";
            }
            return "Follow Me Mode was not active.";
        }

        private void FollowMeLoop(System.Threading.CancellationToken token, float targetAlt)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    // Access GCS position (using HomeLocation as proxy for GCS/Operator position)
                    if (MainV2.comPort.MAV.cs.HomeLocation.Lat == 0 && MainV2.comPort.MAV.cs.HomeLocation.Lng == 0)
                    {
                         System.Threading.Thread.Sleep(1000);
                         continue;
                    }

                    double gcsLat = MainV2.comPort.MAV.cs.HomeLocation.Lat;
                    double gcsLon = MainV2.comPort.MAV.cs.HomeLocation.Lng;

                    string err;
                    if (CheckSafety(gcsLat, gcsLon, targetAlt, out err))
                    {
                        Locationwp wp = CreateWP(gcsLat, gcsLon, targetAlt);
                        MainV2.comPort.setGuidedModeWP(wp);
                    }
                    
                    System.Threading.Thread.Sleep(2000);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("FollowMe Loop Error: " + ex.ToString());
                 _followMeCts = null;
            }
        }
    }
}
