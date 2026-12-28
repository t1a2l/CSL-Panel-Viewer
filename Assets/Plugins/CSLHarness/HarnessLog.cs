using System;
using System.Collections.Generic;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Tiny thread-safe log shown in the harness toolbar.</summary>
    public static class HarnessLog
    {
        private static readonly List<string> lines = new List<string>();
        private static readonly object gate = new object();

        public static int Version { get; private set; }

        /// <summary>Adds a line to the on-screen log and the Unity console.</summary>
        public static void Add(string message)
        {
            Push(message);
            Debug.Log("[Harness] " + message);
        }

        /// <summary>Adds a line to the on-screen log only.</summary>
        public static void Push(string message)
        {
            lock (gate)
            {
                lines.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
                if (lines.Count > 400) lines.RemoveAt(0);
                Version++;
            }
        }

        public static string[] Snapshot()
        {
            lock (gate)
            {
                return lines.ToArray();
            }
        }

        public static void Clear()
        {
            lock (gate)
            {
                lines.Clear();
                Version++;
            }
        }
    }
}
