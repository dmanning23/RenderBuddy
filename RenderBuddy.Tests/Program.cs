using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace RenderBuddy.Tests
{
    /// <summary>
    /// Checks where a point light lands when drawing to the window and to a render target.
    /// This is a console program because macOS needs the game window on the main thread.
    /// </summary>
    public class PointLightTests : Game
    {
        const int Width = 320;
        const int Height = 240;

        // Off center, so that a flip in either direction moves it.
        static readonly Point Light = new Point(80, 60);

        static readonly Viewport FullScreen = new Viewport(0, 0, Width, Height);

        // Uneven bars on every side, so that a wrong offset can't cancel out.
        static readonly Viewport Letterboxed = new Viewport(30, 20, 200, 150);

        int failures;
        bool finished;

        public static int Main()
        {
            using var game = new PointLightTests();
            game.Run();
            return game.finished && game.failures == 0 ? 0 : 1;
        }

        public PointLightTests()
        {
            _ = new GraphicsDeviceManager(this)
            {
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferredBackBufferWidth = Width,
                PreferredBackBufferHeight = Height
            };
            Content.RootDirectory = "Content";
        }

        protected override void Draw(GameTime gameTime)
        {
            if (finished)
            {
                return;
            }

            var renderer = new Renderer(this, Content);
            renderer.LoadContent(GraphicsDevice);
            renderer.ClearLights();
            renderer.AmbientColor = Color.Black;
            renderer.AddPointLight(new Vector3(Light.X, Light.Y, 30f), 2f, Color.White);

            // Facing the viewer, and tilted toward the top of the screen.
            foreach (var normal in new[] { new Vector3(0f, 0f, 1f), new Vector3(0f, -0.6f, 0.8f) })
            {
                CheckLetterbox($"normal {normal}, letterboxed", renderer, CreateSprite(normal));

                foreach (var viewport in new[] { FullScreen, Letterboxed })
                {
                    CheckPointLight(renderer, normal, viewport);
                }
            }

            finished = true;
            Exit();
        }

        /// <summary>
        /// Moving the viewport should move the picture and change nothing else, light included.
        /// </summary>
        void CheckLetterbox(string name, Renderer renderer, TextureInfo sprite)
        {
            var full = DrawSprite(renderer, sprite, null, FullScreen);
            var boxed = DrawSprite(renderer, sprite, null, Letterboxed);

            var worst = 0;
            for (var y = 0; y < Letterboxed.Height; y++)
            {
                for (var x = 0; x < Letterboxed.Width; x++)
                {
                    var moved = boxed[(y + Letterboxed.Y) * Width + x + Letterboxed.X];
                    worst = Math.Max(worst, Math.Abs(moved.R - full[y * Width + x].R));
                }
            }
            Check($"{name}: same picture as full screen, moved", worst <= 2, $"biggest difference {worst}");
        }

        void CheckPointLight(Renderer renderer, Vector3 normal, Viewport viewport)
        {
            var name = $"normal {normal}, {(viewport.X == 0 ? "full screen" : "letterboxed")}";
            var sprite = CreateSprite(normal);
            using var target = new RenderTarget2D(GraphicsDevice, Width, Height);

            // The window is drawn again last, to check that nothing sticks from the target.
            var window = DrawSprite(renderer, sprite, null, viewport);
            var offscreen = DrawSprite(renderer, sprite, target, viewport);
            var windowAgain = DrawSprite(renderer, sprite, null, viewport);

            CheckMatch($"{name}: window matches render target", window, offscreen);
            CheckMatch($"{name}: window after render target", windowAgain, offscreen);

            CheckLightPosition($"{name}: window", window, viewport);
            CheckLightPosition($"{name}: render target", offscreen, viewport);
        }

        TextureInfo CreateSprite(Vector3 normal)
        {
            return new TextureInfo(CreateTexture(Color.White), CreateTexture(new Color((normal + Vector3.One) / 2f)));
        }

        Texture2D CreateTexture(Color color)
        {
            var pixels = new Color[Width * Height];
            Array.Fill(pixels, color);
            var texture = new Texture2D(GraphicsDevice, Width, Height);
            texture.SetData(pixels);
            return texture;
        }

        /// <summary>
        /// Draws the sprite over the viewport, in the window or in the target if there is one, and reads
        /// back the whole picture.
        /// </summary>
        Color[] DrawSprite(Renderer renderer, TextureInfo sprite, RenderTarget2D target, Viewport viewport)
        {
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Clear(Color.Transparent);
            GraphicsDevice.Viewport = viewport;
            renderer.SpriteBatchBegin(BlendState.AlphaBlend, Matrix.Identity);
            renderer.Draw(sprite, Vector2.Zero, Color.White, Color.White, 0f, false, 1f, 0f);
            renderer.SpriteBatchEnd();

            var pixels = new Color[Width * Height];
            if (target == null)
            {
                GraphicsDevice.GetBackBufferData(pixels);
            }
            else
            {
                GraphicsDevice.SetRenderTarget(null);
                target.GetData(pixels);
            }
            return pixels;
        }

        void CheckMatch(string name, Color[] a, Color[] b)
        {
            var worst = 0;
            for (var i = 0; i < a.Length; i++)
            {
                worst = Math.Max(worst, Math.Abs(a[i].R - b[i].R));
            }
            Check(name, worst <= 2, $"biggest difference {worst}");
        }

        /// <summary>
        /// Checks that the picture is bright at the light, and that the light isn't flipped.
        /// </summary>
        void CheckLightPosition(string name, Color[] pixels, Viewport viewport)
        {
            var x = viewport.X + Light.X;
            var y = viewport.Y + Light.Y;
            var atLight = pixels[y * Width + x].R;

            Check($"{name}: bright at the light", atLight > 100, $"{atLight}");
            Check($"{name}: dark where a flip would put it", pixels[(Height - 1 - y) * Width + x].R < 10,
                $"{pixels[(Height - 1 - y) * Width + x].R}");
        }

        void Check(string name, bool ok, string detail)
        {
            if (!ok)
            {
                failures++;
            }
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} ({detail})");
        }
    }
}
