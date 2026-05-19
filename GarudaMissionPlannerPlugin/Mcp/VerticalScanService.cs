using System;
using System.Collections.Generic;
using MissionPlanner;
using MissionPlanner.Utilities;

namespace GarudaMissionPlannerPlugin.Mcp
{
    public class VerticalScanService
    {
        public static List<Locationwp> GenerateVerticalGrid(double startLat, double startLon, float heading, float width, float height, float step, float minAlt)
        {
            List<Locationwp> wps = new List<Locationwp>();
            
            // Calculate plane orientation
            // Heading is 0-360. 
            // The facade plane is usually perpendicular to the heading? Or aligned? 
            // Let's assume the user is facing the building, so the plane is perpendicular to heading.
            // Left to Right scan.
            
            double mToDegLat = 1.0 / 111111.0;
            double mToDegLon = mToDegLat / Math.Cos(startLat * Math.PI / 180.0);
            
            // Plane vector (Perpendicular to heading)
            // If heading is 0 (North), Side vector is 90 (East)
            double sideAngle = (heading + 90) * Math.PI / 180.0;
            
            double dLatSide = Math.Cos(sideAngle) * mToDegLat; // Cos(90) = 0
            double dLonSide = Math.Sin(sideAngle) * mToDegLon; // Sin(90) = 1
            
            // Calculate scan lines (horizontal passes at increasing altitude)
            int numLevels = (int)Math.Ceiling(height / step);
            
            for (int i = 0; i < numLevels; i++)
            {
                float currentAlt = minAlt + (i * step);
                
                // Zig-Zag: Even levels Left->Right (0 -> Width), Odd levels Right->Left (Width -> 0)
                double xStart = (i % 2 == 0) ? 0 : width;
                double xEnd = (i % 2 == 0) ? width : 0; // Fixed from height to width bug
                
                // Waypoint 1
                // Offset from start point along side vector
                double lat1 = startLat + (xStart * dLatSide);
                double lon1 = startLon + (xStart * dLonSide);
                wps.Add(FlightControlService.CreateWP(lat1, lon1, currentAlt));
                
                // Waypoint 2
                double lat2 = startLat + (xEnd * dLatSide);
                double lon2 = startLon + (xEnd * dLonSide);
                wps.Add(FlightControlService.CreateWP(lat2, lon2, currentAlt));
            }
            
            return wps;
        }
    }
}
