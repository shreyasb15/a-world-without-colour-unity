using System;
using System.Collections.Generic;
using UnityEngine;

namespace AWWC.Painting
{
    /// <summary>
    /// Everything in a save except the paint masks themselves, stored as readable JSON
    /// (save.json). The masks go in a separate compressed file (paint.bin).
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string scene;
        public string savedAtUtc;
        public float playSeconds;

        [Header("Player")]
        public Vector3 playerPosition;
        public float playerYaw;
        public float playerPitch;
        public int toolIndex;
        public float tankCurrent;

        [Header("Economy")]
        public float coins;
        public float totalEarned;
        public List<UpgradeLevel> upgrades = new List<UpgradeLevel>();

        [Header("World")]
        public List<string> completedAreas = new List<string>();
        public List<SurfaceState> surfaces = new List<SurfaceState>();

        [Tooltip("Size of paint.bin when this was written, to catch a mismatched pair of files.")]
        public long paintFileBytes;
    }

    [Serializable]
    public class UpgradeLevel
    {
        public string id;
        public int level;
    }

    [Serializable]
    public class SurfaceState
    {
        public string id;
        public float coverage;
        public bool complete;
    }
}
