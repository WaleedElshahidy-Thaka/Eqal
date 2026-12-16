using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics
{
    // Times a fixed full-screen shader at 1080p, so the result depends on the GPU and not on the project's scenes.
    // It runs synchronously and waits on the GPU directly, so it works before the first scene and needs no project settings.
    public static class GpuTest
    {
        const string ShaderResource = "ThakaGraphicsGpuTest";
        const int Width = 1920;
        const int Height = 1080;
        const double FrameSeconds = 1.0 / 60.0;
        // Long enough that the readback stall and timer resolution don't matter, short enough to stay far from driver timeouts.
        const double BatchSeconds = 0.04;
        const int MaxPassesPerBatch = 4096;
        const double WarmupSeconds = 0.25;
        const int MeasuredBatches = 5;

        // Full-screen 1080p passes the GPU can draw in one 60 fps frame, or 0 when the test can't run.
        public static float Run()
        {
            var shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null || !shader.isSupported)
                return 0f;

            var noise = CreateNoise();
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture("_Noise", noise);
            var target = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            target.Create();
            var readback = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var commands = new CommandBuffer { name = "Thaka Graphics GPU test" };

            try
            {
                TimeBatch(1); // compiles the shader and uploads the texture

                int passes = 1;
                while (passes < MaxPassesPerBatch && TimeBatch(passes) < BatchSeconds)
                    passes *= 2;

                // Idle GPUs, laptops especially, need a moment of work to reach their gaming clocks.
                var warmup = Stopwatch.StartNew();
                while (warmup.Elapsed.TotalSeconds < WarmupSeconds)
                    TimeBatch(passes);

                // The fastest batch is the least disturbed by other programs and clock changes.
                double bestSecondsPerPass = double.MaxValue;
                for (int i = 0; i < MeasuredBatches; i++)
                    bestSecondsPerPass = Math.Min(bestSecondsPerPass, TimeBatch(passes) / passes);
                return (float)(FrameSeconds / bestSecondsPerPass);
            }
            finally
            {
                commands.Release();
                target.Release();
                Destroy(target);
                Destroy(readback);
                Destroy(material);
                Destroy(noise);
            }

            double TimeBatch(int count)
            {
                commands.Clear();
                commands.SetRenderTarget(target);
                for (int i = 0; i < count; i++)
                    commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);

                WaitForGpu();
                var timer = Stopwatch.StartNew();
                UnityEngine.Graphics.ExecuteCommandBuffer(commands);
                WaitForGpu();
                return timer.Elapsed.TotalSeconds;
            }

            // Reading a pixel back makes the CPU wait until the GPU has finished everything before it.
            void WaitForGpu()
            {
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                RenderTexture.active = previous;
            }
        }

        static Texture2D CreateNoise()
        {
            const int size = 512;
            var random = new System.Random(1);
            var bytes = new byte[size * size * 4];
            random.NextBytes(bytes);
            var noise = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            noise.SetPixelData(bytes, 0);
            noise.Apply(false, true);
            return noise;
        }

        static void Destroy(UnityEngine.Object obj)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
