using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Thaka.Graphics
{
    [Serializable]
    public class HardwareProfile
    {
        const int IntelVendor = 0x8086;
        const int AmdVendor = 0x1002;
        const int MicrosoftVendor = 0x1414;

        // Dedicated Arc cards carry a model number (A770, B580); the integrated ones are just "Arc Graphics".
        static readonly Regex DedicatedIntel = new(@"Arc.*\b[AB]\d{3}", RegexOptions.IgnoreCase);
        // AMD APUs have no RX/Pro model: "Radeon(TM) Graphics", "Radeon Vega 8 Graphics", "Radeon 780M", Steam Deck's "Custom GPU".
        static readonly Regex IntegratedAmd = new(@"Radeon(\(TM\))? (Graphics|Vega \d+|\d{3}M|R[2-7] Graphics)|Custom GPU", RegexOptions.IgnoreCase);
        static readonly Regex SoftwareRenderer = new(@"Basic Render|llvmpipe|SwiftShader|softpipe", RegexOptions.IgnoreCase);

        public string gpuName;
        public int gpuVendorId;
        public int gpuDeviceId;
        public string graphicsApi;
        public int videoMemoryMB;
        public int shaderLevel;
        public bool supportsComputeShaders;
        public bool supportsRayTracing;
        public string cpuName;
        public int cpuThreads;
        public int systemMemoryMB;
        public string operatingSystem;
        public bool onBattery;
        public bool isMobile;

        public static HardwareProfile Read() => new()
        {
            gpuName = SystemInfo.graphicsDeviceName,
            gpuVendorId = SystemInfo.graphicsDeviceVendorID,
            gpuDeviceId = SystemInfo.graphicsDeviceID,
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            videoMemoryMB = SystemInfo.graphicsMemorySize,
            shaderLevel = SystemInfo.graphicsShaderLevel,
            supportsComputeShaders = SystemInfo.supportsComputeShaders,
            supportsRayTracing = SystemInfo.supportsRayTracing,
            cpuName = SystemInfo.processorType,
            cpuThreads = SystemInfo.processorCount,
            systemMemoryMB = SystemInfo.systemMemorySize,
            operatingSystem = SystemInfo.operatingSystem,
            onBattery = SystemInfo.batteryStatus == BatteryStatus.Discharging,
            isMobile = Application.isMobilePlatform,
        };

        // Changes when the player swaps hardware or graphics API, so the GPU test runs again. Battery state is left out.
        public string Fingerprint() =>
            $"{gpuName}|{gpuVendorId}|{gpuDeviceId}|{graphicsApi}|{videoMemoryMB}|{cpuThreads}|{systemMemoryMB}";

        // Integrated GPUs report a small slice of shared memory as video memory, so that number means little for them.
        // Every phone and tablet GPU shares the system memory.
        public bool IsIntegratedGpu()
        {
            if (isMobile)
                return true;
            string name = gpuName ?? "";
            if (gpuVendorId == IntelVendor)
                return !DedicatedIntel.IsMatch(name);
            if (gpuVendorId == AmdVendor)
                return IntegratedAmd.IsMatch(name);
            return false;
        }

        public bool IsSoftwareRenderer() => gpuVendorId == MicrosoftVendor || SoftwareRenderer.IsMatch(gpuName ?? "");

        public override string ToString() =>
            $"{gpuName} ({graphicsApi}, {videoMemoryMB} MB{(IsIntegratedGpu() ? ", integrated" : "")}), " +
            $"{cpuName} ({cpuThreads} threads), {systemMemoryMB} MB RAM{(onBattery && !isMobile ? ", on battery" : "")}";
    }
}
