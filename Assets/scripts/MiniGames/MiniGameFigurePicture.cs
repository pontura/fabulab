using MiniGames.Shooter;
using UnityEngine;

namespace MiniGames
{
    // An object drawn once into a texture, to show many equal ones at the same time (ex: the grabbables of the bonus
    // zones of the flyer). A whole object is many pieces, each one drawn apart and with its own components: dozens of
    // them make the game stutter. The copies (MiniGameFigure.CreateCopy) are one sprite each, all with the same
    // texture, so they are drawn together.
    // Only for objects that don't animate nor change. The object loads its pieces later: call Tick until IsReady, and
    // use the whole objects meanwhile
    public class MiniGameFigurePicture
    {
        // Far from the view of the stage, so only the camera of the picture sees it
        static readonly Vector3 ModelPosition = new Vector3(1000, 0, 0);
        // Seconds without new pieces until it is taken as loaded
        const float StableTime = 0.25f;
        // Room around the object, so the smooth edges are not cut
        const float Margin = 1.06f;
        const int MinSize = 64;
        const int MaxSize = 512;

        readonly MiniGameStage stage;
        readonly Vector2 box;
        MiniGameFigure model;
        Texture2D texture;
        int pieces;
        float stableTime;

        public string Key { get; private set; }
        public Sprite Sprite { get; private set; }
        // What it can be hit with, around the center of the picture: the pieces of the object, not the whole square
        public HitShape Shape { get; } = new HitShape();
        public bool IsReady => Sprite != null;

        // box: the one the object is fitted in (as MiniGameFigure.Fit). The scale of the object goes on top of it
        public MiniGameFigurePicture(MiniGameStage stage, MiniGameObstacle source, Vector2 box, float objectsScale)
        {
            this.stage = stage;
            this.box = box;
            Key = MiniGameFigure.KeyOf(source);
            model = MiniGameFigure.Create(stage, source, "PictureModel", null, Color.white, 1, 1, objectsScale, 0);
            model.pivot.localPosition = ModelPosition;
        }

        // Every frame until it is ready: waits for the pieces and draws them
        public void Tick(float dt)
        {
            if (IsReady || model == null || model.pivot == null) return;
            model.Fit(box, model.configScale);
            int count = model.Renderers != null ? model.Renderers.Length : 0;
            if (count == 0 || count != pieces) {
                pieces = count;
                stableTime = 0;
                return;
            }
            stableTime += dt;
            if (stableTime >= StableTime) Draw();
        }

        void Draw()
        {
            if (stage.Cam == null || !CenterPivot.GetBounds(model.Renderers, out Bounds bounds)) return;
            Vector3 center = model.pivot.position;
            float half = Mathf.Max(
                Mathf.Max(bounds.max.x - center.x, center.x - bounds.min.x),
                Mathf.Max(bounds.max.y - center.y, center.y - bounds.min.y)) * Margin;
            if (half <= 0) return;

            // Twice the pixels it takes in the view: sharp, and the mipmaps make it smooth
            float viewPixels = stage.Cam.targetTexture != null ? stage.Cam.targetTexture.height : 1024;
            int size = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(half / stage.CameraSize * viewPixels * 2)), MinSize, MaxSize);

            RenderTexture rt = RenderTexture.GetTemporary(size, size, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            Camera cam = new GameObject("PictureCamera").AddComponent<Camera>();
            cam.CopyFrom(stage.Cam);
            cam.enabled = false;
            cam.targetTexture = rt;
            cam.transform.position = new Vector3(center.x, center.y, stage.Cam.transform.position.z);
            cam.transform.rotation = Quaternion.identity;
            cam.orthographicSize = half;
            cam.aspect = 1;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.Render();

            texture = new Texture2D(size, size, TextureFormat.RGBA32, true) {
                name = "FigurePicture_" + Key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            RenderTexture.active = previous;
            cam.targetTexture = null;
            Object.Destroy(cam.gameObject);
            RenderTexture.ReleaseTemporary(rt);

            Color32[] pixels = texture.GetPixels32();
            ToStraightAlpha(pixels);
            texture.SetPixels32(pixels);
            texture.Apply(true, true);

            model.Measure();
            Shape.CopyFrom(model.shape, -(Vector2)center);
            Sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / (half * 2), 0,
                SpriteMeshType.FullRect);
            DestroyModel();
        }

        // Drawn over a transparent background the colors come multiplied by their alpha, and the shader of the sprites
        // multiplies them again: divided here. The transparent pixels take the average color, else the edges would
        // mix with black
        static void ToStraightAlpha(Color32[] pixels)
        {
            long r = 0, g = 0, b = 0, alpha = 0;
            for (int i = 0; i < pixels.Length; i++) {
                Color32 c = pixels[i];
                if (c.a == 0) continue;
                r += c.r; g += c.g; b += c.b; alpha += c.a;
                if (c.a == 255) continue;
                pixels[i] = new Color32(Divide(c.r, c.a), Divide(c.g, c.a), Divide(c.b, c.a), c.a);
            }
            if (alpha == 0) return;
            Color32 clear = new Color32((byte)Mathf.Min(255, r * 255 / alpha), (byte)Mathf.Min(255, g * 255 / alpha),
                (byte)Mathf.Min(255, b * 255 / alpha), 0);
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a == 0) pixels[i] = clear;
        }

        static byte Divide(byte value, byte alpha) => (byte)Mathf.Min(255, value * 255 / alpha);

        void DestroyModel()
        {
            if (model != null && model.pivot != null) Object.Destroy(model.pivot.gameObject);
            model = null;
        }

        // Its copies stop being drawn: only when they are gone (ex: the stage was cleared)
        public void Release()
        {
            DestroyModel();
            if (Sprite != null) Object.Destroy(Sprite);
            if (texture != null) Object.Destroy(texture);
            Sprite = null;
            texture = null;
        }
    }
}
