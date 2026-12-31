using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Spiderbro.Editor.Shipping
{
    public static class WebGLBuild
    {
        private const string DefaultOutputDirectory = "Builds/WebGL";
        private const int WebQualityLevel = 0;
        private const int NativeQualityLevel = 2;

        public static void Build()
        {
            string outputDirectory = GetFullPath(GetArgument("-buildOutput", DefaultOutputDirectory));
            WebGLCompressionFormat compressionFormat = GetCompressionFormat();
            PlayerSettings.WebGL.compressionFormat = compressionFormat;
            PlayerSettings.WebGL.decompressionFallback = compressionFormat != WebGLCompressionFormat.Disabled;

            Build(BuildTarget.WebGL, outputDirectory, compressionFormat.ToString(), WebQualityLevel);
        }

        public static void BuildNative()
        {
            BuildTarget target = GetNativeTarget();
            string outputPath = GetFullPath(GetArgument("-buildOutput", GetDefaultNativeOutput(target)));

            Build(target, outputPath, "None", NativeQualityLevel);
        }

        private static void Build(
            BuildTarget target,
            string outputPath,
            string compression,
            int qualityLevel)
        {
            bool developmentBuild = GetArgument("-buildDevelopment", "0") == "1";
            ApplyVersion();
            QualitySettings.SetQualityLevel(qualityLevel, true);

            string[] scenes = GetEnabledScenes();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("No scenes are enabled in Editor Build Settings.");
            }

            string manifestDirectory = GetManifestDirectory(target, outputPath);
            Directory.CreateDirectory(manifestDirectory);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = target,
                options = developmentBuild
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"WebGL build {report.summary.result}: {report.summary.totalErrors} error(s), "
                    + $"{report.summary.totalWarnings} warning(s).");
            }

            WriteBuildManifest(manifestDirectory, target, developmentBuild, compression);
            Debug.Log(
                $"{target} build completed at {outputPath} "
                + $"({report.summary.totalSize / 1024f / 1024f:0.0} MiB, "
                + $"{report.summary.totalTime.TotalSeconds:0.0}s).");
        }

        private static void ApplyVersion()
        {
            string version = Environment.GetEnvironmentVariable("SPIDERBRO_BUILD_VERSION");
            if (string.IsNullOrWhiteSpace(version)) return;

            version = version.Trim();
            PlayerSettings.bundleVersion = version.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                ? version.Substring(1)
                : version;
        }

        private static string[] GetEnabledScenes()
        {
            List<string> scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenes.Add(scene.path);
                }
            }

            return scenes.ToArray();
        }

        private static WebGLCompressionFormat GetCompressionFormat()
        {
            string requestedFormat = GetArgument("-buildCompression", "Brotli");
            if (!Enum.TryParse(requestedFormat, true, out WebGLCompressionFormat compressionFormat))
            {
                throw new ArgumentException(
                    $"Unknown WebGL compression format '{requestedFormat}'. "
                    + "Use Disabled, Gzip, or Brotli.");
            }

            return compressionFormat;
        }

        private static BuildTarget GetNativeTarget()
        {
            string requestedTarget = GetArgument("-buildTarget", GetHostNativeTargetName());
            switch (requestedTarget.ToLowerInvariant())
            {
                case "linux":
                case "linux64":
                    return BuildTarget.StandaloneLinux64;
                case "windows":
                case "win":
                case "win64":
                    return BuildTarget.StandaloneWindows64;
                case "mac":
                case "macos":
                case "osx":
                    return BuildTarget.StandaloneOSX;
                default:
                    throw new ArgumentException(
                        $"Unknown native build target '{requestedTarget}'. "
                        + "Use Linux64, Windows64, or macOS.");
            }
        }

        private static string GetHostNativeTargetName()
        {
            if (Application.platform == RuntimePlatform.OSXEditor) return "macOS";
            if (Application.platform == RuntimePlatform.WindowsEditor) return "Windows64";
            return "Linux64";
        }

        private static string GetDefaultNativeOutput(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows64:
                    return "Builds/Native/Windows/Spiderbro.exe";
                case BuildTarget.StandaloneOSX:
                    return "Builds/Native/macOS/Spiderbro.app";
                default:
                    return "Builds/Native/Linux/Spiderbro.x86_64";
            }
        }

        private static string GetArgument(string name, string defaultValue)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            for (int index = 0; index < arguments.Length; index++)
            {
                if (arguments[index] == name && index + 1 < arguments.Length)
                {
                    return arguments[index + 1];
                }
            }

            return defaultValue;
        }

        private static string GetFullPath(string path)
        {
            return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
        }

        private static void WriteBuildManifest(
            string outputDirectory,
            BuildTarget target,
            bool developmentBuild,
            string compression)
        {
            BuildManifest manifest = new BuildManifest
            {
                unityVersion = Application.unityVersion,
                productVersion = PlayerSettings.bundleVersion,
                buildTarget = target.ToString(),
                compression = compression,
                development = developmentBuild,
                commit = Environment.GetEnvironmentVariable("GITHUB_SHA") ?? string.Empty,
                createdAtUtc = DateTime.UtcNow.ToString("O")
            };

            File.WriteAllText(
                Path.Combine(outputDirectory, "build-manifest.json"),
                JsonUtility.ToJson(manifest, true) + "\n");
        }

        private static string GetManifestDirectory(BuildTarget target, string outputPath)
        {
            if (target == BuildTarget.WebGL) return outputPath;

            string parent = Path.GetDirectoryName(outputPath);
            return string.IsNullOrEmpty(parent) ? Directory.GetCurrentDirectory() : parent;
        }

        [Serializable]
        private sealed class BuildManifest
        {
            public string unityVersion;
            public string productVersion;
            public string buildTarget;
            public string compression;
            public bool development;
            public string commit;
            public string createdAtUtc;
        }
    }
}
