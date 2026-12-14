using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames
{
    // "+5": the points just won (not the ones of the distance), shown over the game where they were won.
    // It rises, fades out and destroys itself. Goes in a prefab with a text
    public class MiniGamePointsPopup : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [Tooltip("Optional: takes the background color of the minigame (MiniGameConfig.uiBackgroundColor)")]
        [SerializeField] Graphic background;
        [SerializeField] string format = "+{0}";
        [Tooltip("Seconds it is shown")]
        [SerializeField] float duration = 0.9f;
        [Tooltip("Pixels it rises")]
        [SerializeField] float rise = 80;

        // Creates one over the RawImage that shows the game, on the point of the world where the points were won.
        // backgroundColor, fontColor: names of UIPaletteColors (empty: the colors of the prefab)
        public static void Spawn(MiniGamePointsPopup prefab, RawImage view, Camera cam, Vector3 worldPosition, int points,
            string backgroundColor = null, string fontColor = null, string font = null)
        {
            if (prefab == null || view == null || cam == null || points == 0)
                return;
            RectTransform area = view.rectTransform;
            MiniGamePointsPopup popup = Instantiate(prefab, area);
            // From the camera of the game to the rect of the image (it shows the whole texture)
            Vector3 viewport = cam.WorldToViewportPoint(worldPosition);
            Rect rect = area.rect;
            RectTransform rt = (RectTransform)popup.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(
                rect.xMin + Mathf.Clamp01(viewport.x) * rect.width - rect.center.x,
                rect.yMin + Mathf.Clamp01(viewport.y) * rect.height - rect.center.y);
            popup.SetColors(backgroundColor, fontColor);
            // font: the id of a font of FontAssets, as text (empty: the one of the prefab)
            TMP_FontAsset fontAsset = MinigameUIContainer.GetFont(font);
            if (fontAsset != null && popup.text != null)
                popup.text.font = fontAsset;
            popup.Show(points);
        }

        public void SetColors(string backgroundColor, string fontColor)
        {
            if (background != null && UIPaletteColors.TryGet(backgroundColor, out Color bg))
                background.color = bg;
            if (text != null && UIPaletteColors.TryGet(fontColor, out Color font))
                text.color = font;
        }

        public void Show(int points)
        {
            if (text != null)
                text.text = string.Format(format, points);
            StartCoroutine(Animate());
        }

        IEnumerator Animate()
        {
            RectTransform rt = (RectTransform)transform;
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
                group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Vector2 start = rt.anchoredPosition;
            for (float t = 0; t < duration; t += Time.deltaTime) {
                float n = t / duration;
                rt.anchoredPosition = start + Vector2.up * rise * (1 - (1 - n) * (1 - n)); // fast at first, then softer
                group.alpha = n < 0.5f ? 1 : 1 - (n - 0.5f) * 2; // fades out in the second half
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
