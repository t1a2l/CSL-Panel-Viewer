using System;
using System.Linq;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The roads of the sample city: the bus line with its stops, the street and the junction.</summary>
    static class SampleRoads
    {
        const float ArmLength = 80f;
        const uint FirstLane = 1000;

        static readonly string[] stopNames = { "Harbor", "City Hall", "Sunset Park", "University", "Old Town", "Airport" };
        static readonly string[] armNames = { "North Road", "East Road", "South Road", "West Road" };
        static readonly Vector3[] armWays = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        public static void Make()
        {
            Samples.Try("bus line", MakeBusLine);
            Samples.Try("road", MakeStreet);
            Samples.Try("junction", MakeJunction);
        }

        static void MakeBusLine()
        {
            var info = Samples.Info<TransportInfo>("Bus", ItemClass.Service.PublicTransport);
            info.m_transportType = TransportInfo.TransportType.Bus;
            info.m_vehicleType = VehicleInfo.VehicleType.Car;
            info.m_class.m_subService = ItemClass.SubService.PublicTransportBus;
            MakeLine(Samples.AddPrefab(info), Samples.Bus);
            Singleton<VehicleManager>.instance.m_vehicles.m_buffer[Samples.Bus].m_transportLine = Samples.Line;
            Samples.Name(new InstanceID { TransportLine = Samples.Line }, "Harbor Line");
        }

        /// <summary>The sample line: six stops in a circle, with waiting people, and the given vehicles.</summary>
        public static void MakeLine(ushort info, ushort firstVehicle)
        {
            for (int i = 0; i < stopNames.Length; i++) MakeStop(i);
            ref TransportLine line = ref Singleton<TransportManager>.instance.m_lines.m_buffer[Samples.Line];
            line.m_flags = TransportLine.Flags.Created | TransportLine.Flags.Complete | TransportLine.Flags.CustomName | TransportLine.Flags.CustomColor;
            line.m_infoIndex = info;
            line.m_vehicles = firstVehicle;
            line.m_stops = Samples.Stop;
            line.m_lineNumber = 1;
            line.m_budget = 100;
            line.m_ticketPrice = 200;
            line.m_color = new Color32(60, 120, 220, 255);
            line.m_totalLength = 5400f;
            line.m_averageInterval = 20;
            line.m_passengers.m_residentPassengers.m_finalCount = line.m_passengers.m_residentPassengers.m_averageCount = 1480;
            line.m_passengers.m_touristPassengers.m_finalCount = line.m_passengers.m_touristPassengers.m_averageCount = 260;
            line.m_passengers.m_childPassengers.m_averageCount = 140;
            line.m_passengers.m_teenPassengers.m_averageCount = 210;
            line.m_passengers.m_youngPassengers.m_averageCount = 380;
            line.m_passengers.m_adultPassengers.m_averageCount = 560;
            line.m_passengers.m_seniorPassengers.m_averageCount = 190;
            line.m_passengers.m_carOwningPassengers.m_averageCount = 150;
        }

        /// <summary>A stop, and the segment with the same number from it to the next stop.</summary>
        static void MakeStop(int number)
        {
            var net = Singleton<NetManager>.instance;
            int count = stopNames.Length;
            var id = (ushort)(Samples.Stop + number);
            var angle = number * Mathf.PI * 2f / count;

            ref NetNode stop = ref net.m_nodes.m_buffer[id];
            stop.m_flags = NetNode.Flags.Created;
            stop.m_infoIndex = net.m_segments.m_buffer[Samples.Road].m_infoIndex;
            stop.m_transportLine = Samples.Line;
            stop.m_segment0 = id;
            stop.m_segment1 = (ushort)(Samples.Stop + (number + count - 1) % count);
            stop.m_position = new Vector3(Mathf.Cos(angle) * 900f, 0f, Mathf.Sin(angle) * 900f);

            ref NetSegment way = ref net.m_segments.m_buffer[id];
            way.m_flags = NetSegment.Flags.Created;
            way.m_infoIndex = stop.m_infoIndex;
            way.m_startNode = id;
            way.m_endNode = (ushort)(Samples.Stop + (number + 1) % count);
            way.m_averageLength = 900f;
            Samples.Name(new InstanceID { NetNode = id }, stopNames[number]);
        }

        /// <summary>A plain street without lanes, for the panel of a road.</summary>
        static void MakeStreet()
        {
            var net = Singleton<NetManager>.instance;
            var info = Samples.Info<NetInfo>("Basic Road", ItemClass.Service.Road);
            var ai = info.gameObject.AddComponent<RoadAI>();
            ai.m_info = info;
            info.m_netAI = ai;
            info.m_lanes = new NetInfo.Lane[0];
            info.m_sortedLanes = new int[0];
            var index = Samples.AddPrefab(info);

            ref NetSegment street = ref net.m_segments.m_buffer[Samples.Road];
            street.m_infoIndex = index;
            street.m_flags = NetSegment.Flags.Created;
            street.m_startNode = 1;
            street.m_endNode = 2;
            street.m_averageLength = 80f;
            for (int id = 1; id <= 2; id++)
            {
                ref NetNode end = ref net.m_nodes.m_buffer[id];
                end.m_flags = NetNode.Flags.Created;
                end.m_infoIndex = index;
                end.m_segment0 = Samples.Road;
                end.m_position = new Vector3(id * 80f, 0f, 0f);
            }
            Samples.Name(new InstanceID { NetSegment = Samples.Road }, "Harbor Street");

            // the stops of the line were made before there was a road
            for (int i = 0; i < stopNames.Length; i++)
            {
                net.m_nodes.m_buffer[Samples.Stop + i].m_infoIndex = index;
                net.m_segments.m_buffer[Samples.Stop + i].m_infoIndex = index;
            }
        }

        // ---------------------------------------------------------------- the junction

        /// <summary>Four roads with two lanes each way that meet, with traffic lights, for tools that work on roads.</summary>
        static void MakeJunction()
        {
            var info = MakeJunctionRoad();
            var index = Samples.AddPrefab(info);
            ref NetNode middle = ref Singleton<NetManager>.instance.m_nodes.m_buffer[Samples.Junction];
            middle.m_flags = NetNode.Flags.Created | NetNode.Flags.Junction | NetNode.Flags.TrafficLights | NetNode.Flags.OnGround;
            middle.m_infoIndex = index;
            middle.m_position = Samples.JunctionPosition;
            middle.m_bounds = new Bounds(middle.m_position, new Vector3(24f, 10f, 24f));
            middle.m_segment0 = Arm(0);
            middle.m_segment1 = Arm(1);
            middle.m_segment2 = Arm(2);
            middle.m_segment3 = Arm(3);
            for (int i = 0; i < 4; i++) MakeArm(i, info, index);
            AddToGrid("InitializeNode", Samples.Junction, middle);
            if (Roads.Real) Roads.Lanes();
        }

        /// <summary>The number of an arm of the junction, for the segment and for the node at its end. They count clockwise.</summary>
        static ushort Arm(int number)
        {
            return (ushort)(Samples.Junction + 1 + number % 4);
        }

        static NetInfo MakeJunctionRoad()
        {
            var info = Samples.Info<NetInfo>("Medium Road", ItemClass.Service.Road);
            var ai = info.gameObject.AddComponent<RoadAI>();
            ai.m_info = info;
            ai.m_trafficLights = true;
            info.m_netAI = ai;
            if (!Roads.Fill(info))
            {
                info.m_lanes = new[]
                {
                    Pavement(-9f), DrivingLane(-4.5f, false), DrivingLane(-1.5f, false),
                    DrivingLane(1.5f, true), DrivingLane(4.5f, true), Pavement(9f),
                };
                info.m_halfWidth = 16f;
                info.m_pavementWidth = 5f;
                info.m_minCornerOffset = 22f;
            }
            CountLanes(info);
            info.m_class.m_layer = ItemClass.Layer.Default;
            info.m_minHeight = -1f;
            info.m_maxHeight = 5f;
            info.m_maxTurnAngleCos = -1f;
            info.m_hasForwardVehicleLanes = info.m_hasBackwardVehicleLanes = true;
            info.m_forwardVehicleLaneCount = info.m_backwardVehicleLaneCount = 2;
            info.m_vehicleTypes = VehicleInfo.VehicleType.Car;
            info.m_averageVehicleLaneSpeed = 1f;
            info.m_hasPedestrianLanes = true;
            info.m_nodes = new NetInfo.Node[0];
            info.m_segments = new NetInfo.Segment[0];
            return info;
        }

        static NetInfo.Lane Pavement(float position)
        {
            return new NetInfo.Lane
            {
                m_position = position,
                m_width = 3f,
                m_speedLimit = 0.25f,
                m_allowConnect = true,
                m_laneType = NetInfo.LaneType.Pedestrian,
                m_vehicleType = VehicleInfo.VehicleType.None,
                m_direction = NetInfo.Direction.Both,
                m_finalDirection = NetInfo.Direction.Both,
            };
        }

        static NetInfo.Lane DrivingLane(float position, bool forward)
        {
            var way = forward ? NetInfo.Direction.Forward : NetInfo.Direction.Backward;
            return new NetInfo.Lane
            {
                m_position = position,
                m_width = 3f,
                m_speedLimit = 1f,
                m_allowConnect = true,
                m_laneType = NetInfo.LaneType.Vehicle,
                m_vehicleType = VehicleInfo.VehicleType.Car,
                m_direction = way,
                m_finalDirection = way,
            };
        }

        /// <summary>What the game works out from the lanes of a road.</summary>
        static void CountLanes(NetInfo info)
        {
            info.m_hasParkingSpaces = info.m_lanes.Any(l => (l.m_laneType & NetInfo.LaneType.Parking) != 0);
            info.m_laneTypes = NetInfo.LaneType.Vehicle | NetInfo.LaneType.Pedestrian | (info.m_hasParkingSpaces ? NetInfo.LaneType.Parking : 0);
            info.m_sortedLanes = Enumerable.Range(0, info.m_lanes.Length).OrderBy(i => info.m_lanes[i].m_position).ToArray();

            // each lane has a number among those of the same kind and way, counted from the middle of the road
            foreach (var kind in info.m_lanes.GroupBy(l => new { l.m_laneType, l.m_finalDirection }))
            {
                var alike = kind.OrderBy(l => Mathf.Abs(l.m_position)).ToList();
                for (int i = 0; i < alike.Count; i++)
                {
                    alike[i].m_similarLaneIndex = i;
                    alike[i].m_similarLaneCount = alike.Count;
                }
            }
        }

        static void MakeArm(int number, NetInfo info, ushort index)
        {
            var net = Singleton<NetManager>.instance;
            var id = Arm(number);
            var way = armWays[number];

            ref NetNode end = ref net.m_nodes.m_buffer[id];
            end.m_flags = NetNode.Flags.Created | NetNode.Flags.End | NetNode.Flags.OnGround;
            end.m_infoIndex = index;
            end.m_position = Samples.JunctionPosition + way * ArmLength;
            end.m_bounds = new Bounds(end.m_position, new Vector3(24f, 10f, 24f));
            end.m_segment0 = id;

            ref NetSegment road = ref net.m_segments.m_buffer[id];
            road.m_flags = NetSegment.Flags.Created;
            road.m_infoIndex = index;
            road.m_startNode = Samples.Junction;
            road.m_endNode = id;
            road.m_startDirection = way;
            road.m_endDirection = -way;
            road.m_averageLength = ArmLength;
            road.m_middlePosition = Samples.JunctionPosition + way * ArmLength / 2f;
            road.m_bounds = new Bounds(road.m_middlePosition, new Vector3(80f, 20f, 80f));
            road.m_startLeftSegment = Arm(number + 1);
            road.m_startRightSegment = Arm(number + 3);
            road.m_lanes = FirstLane + (uint)(number * info.m_lanes.Length);
            MakeLanes(id, road.m_lanes, info, way);

            AddToGrid("InitializeNode", id, end);
            AddToGrid("InitializeSegment", id, road);
            Samples.Name(new InstanceID { NetSegment = id }, armNames[number]);
        }

        static void MakeLanes(ushort segment, uint first, NetInfo info, Vector3 way)
        {
            var lanes = Singleton<NetManager>.instance.m_lanes.m_buffer;
            var side = Vector3.Cross(Vector3.up, way);
            for (int i = 0; i < info.m_lanes.Length; i++)
            {
                var kind = info.m_lanes[i];
                var from = Samples.JunctionPosition + side * kind.m_position + Vector3.up * kind.m_verticalOffset;
                ref NetLane lane = ref lanes[first + i];
                lane.m_segment = segment;
                lane.m_nextLane = i + 1 < info.m_lanes.Length ? first + (uint)i + 1 : 0u;
                lane.m_length = ArmLength;
                lane.m_bezier = new Bezier3 { a = from, b = from + way * 26f, c = from + way * 53f, d = from + way * ArmLength };
                lane.m_flags = (ushort)(NetLane.Flags.Created | Arrows(kind));
            }
        }

        /// <summary>The arrows on the lanes that lead to the junction: the inner one goes left and straight on, the outer one straight on and
        /// right.</summary>
        static NetLane.Flags Arrows(NetInfo.Lane lane)
        {
            bool toJunction = lane.m_laneType == NetInfo.LaneType.Vehicle && lane.m_finalDirection == NetInfo.Direction.Backward;
            if (!toJunction) return NetLane.Flags.None;
            return lane.m_similarLaneIndex == 0 ? NetLane.Flags.LeftForward : NetLane.Flags.ForwardRight;
        }

        /// <summary>Puts a node or segment in the game's lists by place, in which tools look for what is under the mouse.</summary>
        static void AddToGrid(string method, ushort id, object item)
        {
            typeof(NetManager).GetMethod(method, All).Invoke(Singleton<NetManager>.instance, new object[] { id, item });
        }
    }
}
