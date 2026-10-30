using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class GeneralOptions
    {
        public const string AutoBackend = "auto";

        [Tooltip("Minimum level written to the console.")]
        [SerializeField] internal LogLevel logLevel = LogLevel.Info;

        [Tooltip("Start OneNet automatically when the game starts. No scene object needed.")]
        [SerializeField] internal bool autoInitialize = true;

        [Tooltip("Backend id, or \"auto\" to pick the installed one.")]
        [SerializeField] internal string backendId = AutoBackend;

        public LogLevel LogLevel => logLevel;
        public bool AutoInitialize => autoInitialize;
        public string BackendId => backendId;

        internal void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(backendId)) backendId = AutoBackend;
        }
    }
}
