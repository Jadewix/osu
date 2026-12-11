// Not part of osu!. The TestFlight workflow copies this into osu.iOS/ when its
// "startup_probe" input is ticked, and calls it from AppDelegate.CreateGame().
//
// Why: osu! crashed at launch with a NullReferenceException in
// RawCachingGlyphStore, because osu!framework's TextureLoaderStore.Get() swallows
// whatever exception decoding a PNG throws and returns null. This probe decodes
// one font page each way the game would and writes the real error to
// Documents/startup-probe.txt (visible in Files > On My iPhone > osu!).

#nullable enable

using System;
using System.IO;
using System.Reflection;
using System.Text;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Game.Resources;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.iOS
{
    internal static class StartupProbe
    {
        private const string font_page = "Fonts/Torus/Torus-Regular_0.png";

        public static void Run(GameHost host)
        {
            var log = new StringBuilder();
            log.AppendLine($"startup probe {DateTime.Now:O} on {Environment.OSVersion}, .NET {Environment.Version}");

            try
            {
                var resources = new DllResourceStore(OsuResources.ResourceAssembly);

                step("1. raw bytes from osu.Game.Resources", () => resources.Get(font_page) is byte[] b ? $"{b.Length} bytes" : "returned NULL");

                step("2. managed decode (ImageSharp)", () =>
                {
                    using var s = resources.GetStream(font_page);
                    using var img = Image.Load<Rgba32>(s);
                    return $"{img.Width}x{img.Height}";
                });

                step("3. UIImage.LoadFromData", () =>
                {
                    using var data = Foundation.NSData.FromArray(resources.Get(font_page));
                    using var ui = UIKit.UIImage.LoadFromData(data);
                    return ui == null ? "returned NULL" : $"{ui.Size}, CGImage {(ui.CGImage == null ? "NULL" : "ok")}";
                });

                // What osu! actually uses on iOS: IOSTextureLoaderStore.ImageFromStream (UIImage -> CGImage -> vImage).
                step("4. osu!framework iOS texture loader", () =>
                {
                    var loader = host.CreateTextureLoaderStore(resources);
                    var method = loader.GetType().GetMethod("ImageFromStream", BindingFlags.Instance | BindingFlags.NonPublic)
                                 ?? throw new MissingMethodException(loader.GetType().FullName, "ImageFromStream");

                    using var s = resources.GetStream(font_page);
                    using var img = (Image)method.MakeGenericMethod(typeof(Rgba32)).Invoke(loader, new object[] { s })!;
                    return $"{loader.GetType().Name}: {img.Width}x{img.Height}";
                });

                step("5. TextureLoaderStore.Get (what the game calls)", () =>
                {
                    var upload = host.CreateTextureLoaderStore(resources).Get(font_page);
                    return upload == null ? "returned NULL (this is the crash)" : $"{upload.Width}x{upload.Height}";
                });
            }
            catch (Exception e)
            {
                log.AppendLine($"probe itself failed: {e}");
            }

            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "startup-probe.txt");
                File.WriteAllText(path, log.ToString());
            }
            catch
            {
                // Never let the probe stop the game from starting.
            }

            void step(string name, Func<object?> action)
            {
                try
                {
                    log.AppendLine($"{name}: OK, {action()}");
                }
                catch (Exception e)
                {
                    var real = e is TargetInvocationException { InnerException: not null } t ? t.InnerException : e;
                    log.AppendLine($"{name}: FAILED");
                    log.AppendLine(real.ToString());
                }

                log.AppendLine();
            }
        }
    }
}
