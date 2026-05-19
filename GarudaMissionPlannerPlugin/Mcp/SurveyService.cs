using System;
using System.Collections.Generic;
using MissionPlanner;
using MissionPlanner.Utilities;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class SurveyService
    {
        public static List<Locationwp> GenerateGrid(double startLat, double startLon, float width, float height, float spacing, float altitude)
        {
            List<Locationwp> wps = new List<Locationwp>();
            
            // Basic approximation: 1 degree latitude ~ 111,111 meters
            double mToDegLat = 1.0 / 111111.0;
            double mToDegLon = mToDegLat / Math.Cos(startLat * Math.PI / 180.0);

            // Calculate bounding box corners relative to start (Top-Left start assuming heading North=Up)
            // Let's assume the grid is aligned North/East for simplicity unless heading is provided.
            // Width = East, Height = North
            
            int numLegs = (int)Math.Ceiling(width / spacing);
            
            for (int i = 0; i < numLegs; i++)
            {
                // West to East progress
                double xOffset = i * spacing;
                
                // Determine Y direction (Zig-Zag)
                // Even legs go North (0 -> Height), Odd legs go South (Height -> 0)
                double yStart = (i % 2 == 0) ? 0 : height;
                double yEnd = (i % 2 == 0) ? height : 0;
                
                // Waypoint 1 of leg
                double lat1 = startLat + (yStart * mToDegLat);
                double lon1 = startLon + (xOffset * mToDegLon);
                wps.Add(CreateWP(lat1, lon1, altitude));
                
                // Waypoint 2 of leg
                double lat2 = startLat + (yEnd * mToDegLat);
                double lon2 = startLon + (xOffset * mToDegLon);
                wps.Add(CreateWP(lat2, lon2, altitude));
            }
            
            return wps;
        }

        private static Locationwp CreateWP(double lat, double lon, float alt)
        {
            Locationwp wp = new Locationwp();
            wp.lat = lat;
            wp.lng = lon;
            wp.alt = alt;
            wp.id = (byte)MAVLink.MAV_CMD.WAYPOINT;
            return wp;
        }
    }
}
