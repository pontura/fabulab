using UnityEngine;

namespace MiniGames
{
    // White shapes drawn once in code (1 world unit wide, pivot at the center), tinted by each renderer
    public static class MiniGameShapes
    {
        // Big enough for a shape that fills a good part of the view (ex: the pads of the simon) without pixels
        const int Size = 256;
        // Samples per pixel along each axis: soft edges for every shape (ex: the heart, drawn as inside / outside)
        const int Supersample = 3;

        static Sprite heart;
        static Sprite circle;
        static Sprite roundedSquare;

        public static Sprite Heart => heart ??= Draw("Heart", (x, y) => {
            // The curve (x² + y² - 1)³ - x² y³ <= 0
            float px = x * 2.6f - 1.3f;
            float py = y * 2.6f - 1.2f;
            float a = px * px + py * py - 1;
            return a * a * a - px * px * py * py * py <= 0 ? 1 : 0;
        });

        // Smooth edges
        public static Sprite Circle => circle ??= Draw("Circle", (x, y) => {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
            return Mathf.Clamp01((0.5f - d) * Size);
        });

        public static Sprite RoundedSquare => roundedSquare ??= Draw("RoundedSquare", (x, y) => {
            const float r = 0.2f;
            float dx = Mathf.Max(0, Mathf.Abs(x - 0.5f) - (0.5f - r));
            float dy = Mathf.Max(0, Mathf.Abs(y - 0.5f) - (0.5f - r));
            return Mathf.Clamp01((r - Mathf.Sqrt(dx * dx + dy * dy)) * Size);
        });

        // alpha(x, y): x, y from 0 to 1
        static Sprite Draw(string name, System.Func<float, float, float> alpha)
        {
            // Mipmaps: also smooth when it is shown small (ex: the hearts)
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            Color[] pixels = new Color[Size * Size];
            const float samples = Supersample * Supersample;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++) {
                    float a = 0;
                    for (int sy = 0; sy < Supersample; sy++)
                        for (int sx = 0; sx < Supersample; sx++)
                            a += alpha((x + (sx + 0.5f) / Supersample) / Size, (y + (sy + 0.5f) / Supersample) / Size);
                    pixels[y * Size + x] = new Color(1, 1, 1, a / samples);
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        // A renderer of one of these shapes on the stage
        public static SpriteRenderer Create(Transform parent, string name, Sprite sprite, Vector3 localPosition,
            Vector2 size, Color color, int sortingOrder)
        {
            SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = localPosition;
            sr.transform.localScale = new Vector3(size.x, size.y, 1);
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }
    }

    // The lives of a game: hearts in a row from the top left corner of the view (lost ones grayed)
    [System.Serializable]
    public class MiniGameHearts
    {
        [Tooltip("Where the first heart is: from the top left corner of the view")]
        [SerializeField] Vector2 offset = new Vector2(0.55f, 0.55f);
        [SerializeField] float size = 0.5f;
        [SerializeField] float spacing = 0.6f;
        [SerializeField] Color color = new Color(0.95f, 0.25f, 0.35f);
        [SerializeField] Color lostColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);

        readonly System.Collections.Generic.List<SpriteRenderer> hearts = new System.Collections.Generic.List<SpriteRenderer>();
        float[] pulses;

        // parent: what holds them, at the center of the view (ex: one that follows a camera that moves). Null: the
        // content of the stage (the camera never moves)
        public void Create(MiniGameStage stage, int count, Transform parent = null)
        {
            hearts.Clear();
            float half = stage.CameraSize;
            for (int i = 0; i < count; i++)
                hearts.Add(MiniGameShapes.Create(parent != null ? parent : stage.Content, "Heart_" + (i + 1), MiniGameShapes.Heart,
                    new Vector3(-half + offset.x + i * spacing, half - offset.y, -0.5f), Vector2.one * size, color, 500));
            pulses = new float[count];
        }

        public void Clear()
        {
            hearts.Clear();
        }

        public void Show(int livesLeft)
        {
            for (int i = 0; i < hearts.Count; i++) {
                if (hearts[i] == null) continue;
                bool lost = i >= livesLeft;
                // The one just lost bounces
                if (lost && hearts[i].color != lostColor && pulses != null) pulses[i] = 1;
                hearts[i].color = lost ? lostColor : color;
            }
        }

        public void Tick(float dt)
        {
            if (pulses == null) return;
            for (int i = 0; i < hearts.Count && i < pulses.Length; i++) {
                if (hearts[i] == null || pulses[i] <= 0) continue;
                pulses[i] = Mathf.Max(0, pulses[i] - dt * 3);
                hearts[i].transform.localScale = Vector3.one * size * (1 + Mathf.Sin((1 - pulses[i]) * Mathf.PI) * 0.5f);
            }
        }
    }
}
