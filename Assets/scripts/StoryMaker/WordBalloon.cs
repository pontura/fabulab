using System;
using UnityEngine;
using UnityEngine.UI;

namespace Yaguar.StoryMaker.Editor
{
    public class WordBalloon : SceneObject
    {
        public TMPro.TMP_Text field;

        int standardSize = 22;
        int genericSize = 60;

        public enum balloonTypes {
            speech,
            scream,
            thought,
            generic,
            title
        }

        public balloonTypes balloonType;

        [SerializeField] Sprite arrowSimple;
        [SerializeField] Sprite arrowThink;

        [SerializeField] Image image;
        [SerializeField] Image[] arrows;
        [SerializeField] Canvas canvas;

        [field:SerializeField] public Sprite[] balloonSprites { get; private set; }
        [field: SerializeField] public Sprite[] balloonIcons { get; private set; }

        // Set while a story plays again from its start (the splash of a minigame, that loops): the balloons appear
        // at once. Their entry animation (the "entry" state of the animator of their canvas) is played only the
        // first time. Activating a GameObject restarts its animator, so without this it pops in on every loop
        public static bool SkipEntryAnimation;
        // Set while a minigame plays a story (MiniGameCutscene): the animator keeps its state when the balloon is
        // hidden (keepAnimatorStateOnDisable), so a balloon shown again, on the next loop of the story, is already at
        // the end of its entry instead of starting it again. It doesn't depend on when in the frame it is shown
        public static bool KeepEntryDone;
        static readonly int EntryState = Animator.StringToHash("entry");
        bool skipEntryPending;

        Animator EntryAnimator => canvas != null ? canvas.GetComponent<Animator>() : null;

        void OnEnable()
        {
            skipEntryPending = SkipEntryAnimation;
            Animator animator = EntryAnimator;
            if (animator != null)
                animator.keepAnimatorStateOnDisable = KeepEntryDone;
        }

        // In Update, before the animators are evaluated: the first frame drawn is already the end of the entry
        void Update()
        {
            if (!skipEntryPending)
                return;
            skipEntryPending = false;
            Animator animator = EntryAnimator;
            if (animator != null && animator.isActiveAndEnabled && animator.HasState(0, EntryState))
                animator.Play(EntryState, 0, 1);
        }

        public void SetField(string text)
        {
            field.text = text;
            (GetData() as SOWordBalloonData).inputValue = text;
            fitPending = true;
        }
        public void SetDirection(int direction)
        {
            (GetData() as SOWordBalloonData).direction = direction;
            SetDirectionArrow(direction);
        }
        public void SetFont(int id)
        {
            (GetData() as SOWordBalloonData).fontId = id;
            Fonts font = Scenario.Instance.sceneObjectsManager.FontAssets.GetFont(id);
            field.font = font.fontAsset;
            fitPending = true;
        }

        // The balloon grows with its text (its canvas fits it), and SceneObject.Init sizes the collider only from the
        // renderers (it has none: it is UI). The collider, that gets the clicks and is the frame of the selection, is
        // fitted to its picture once the canvas has its new size
        bool fitPending;

        void LateUpdate()
        {
            if (!fitPending)
                return;
            fitPending = false;
            FitCollider();
        }

        void FitCollider()
        {
            BoxCollider2D box = GetComponent<BoxCollider2D>();
            if (box == null || image == null)
                return;
            Canvas.ForceUpdateCanvases();
            Vector3[] corners = new Vector3[4];
            image.rectTransform.GetWorldCorners(corners);
            Bounds local = new Bounds(transform.InverseTransformPoint(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                local.Encapsulate(transform.InverseTransformPoint(corners[i]));
            if (local.size.x <= 0 || local.size.y <= 0)
                return;
            box.offset = local.center;
            box.size = local.size;
            RefreshSelection();
        }

        // The colors of the prefab: back to them when the balloon has none ("Por defecto")
        Color defaultBgColor;
        Color defaultFontColor;
        bool hasDefaultColors;

        // Names of UIPaletteColors (empty: the color of the prefab). The background also colors the arrows
        public void SetColors(string bgColor, string fontColor)
        {
            SOWordBalloonData data = GetData() as SOWordBalloonData;
            data.bgColor = bgColor;
            data.fontColor = fontColor;
            if (!hasDefaultColors) {
                hasDefaultColors = true;
                defaultBgColor = image.color;
                defaultFontColor = field.color;
            }
            Color bg = UIPaletteColors.TryGet(bgColor, out Color c) ? c : defaultBgColor;
            image.color = bg;
            foreach (Image arrow in arrows)
                arrow.color = bg;
            field.color = UIPaletteColors.TryGet(fontColor, out Color f) ? f : defaultFontColor;
        }

        public override void OnInit() {

            SOData soData = GetData();
            if (soData == null)
                return;
            /*if (soData.customization != null && soData.customization.Length > 0)
                SetField(GetData().customization);*/

            SetField((soData as SOWordBalloonData).inputValue);
           

            //BoxCollider2D collider = GetComponent<BoxCollider2D>();
            //collider.size = new Vector2(10, 10);
            if (Enum.IsDefined(typeof(balloonTypes), soData.id))
                balloonType = (balloonTypes)Enum.Parse(typeof(balloonTypes), soData.id);
            else
                balloonType = balloonTypes.generic;
            SetArrow(); 
            int direction = (soData as SOWordBalloonData).direction;            
            SetDirection(direction);
            SetDirectionArrow(direction);
            int fontId = (soData as SOWordBalloonData).fontId;
            SetFont(fontId);
            SetColors((soData as SOWordBalloonData).bgColor, (soData as SOWordBalloonData).fontColor);

            image.sprite = balloonSprites[(int)balloonType];
            data.pos.z = -990;
            gameObject.transform.localPosition = data.pos.ToVector3();

            if (balloonType == balloonTypes.generic || balloonType == balloonTypes.title)
            {
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(genericSize, canvas.GetComponent<RectTransform>().sizeDelta.y);
                foreach (Image i in arrows)
                    i.enabled = false;
            }
            else
            {
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(standardSize, canvas.GetComponent<RectTransform>().sizeDelta.y);
                foreach (Image i in arrows)
                    i.enabled =true;
            }
            fitPending = true;
        }
        void SetArrow()
        {
            Sprite arrow = arrowSimple;
            if (balloonType == balloonTypes.thought) arrow = arrowThink;

            if(balloonType != balloonTypes.generic)
                foreach (Image i in arrows)
                    i.sprite = arrow;
        }
        public override void UpdatePos()
        {
            Vector3 scale = image.transform.localScale;
            V3 lastPos = data.pos;
            base.UpdatePos();
            V3 pos = data.pos;
            Vector2 v2 = new Vector2(pos.x - lastPos.x, pos.y - lastPos.y);
            int p = Quantize8Stable(v2);
            if (p>= 0)
                SetDirection(p);
        }
        void SetDirectionArrow(int dir)
        {
            foreach (Image i in arrows)
                i.gameObject.SetActive(false);
            arrows[dir].gameObject.SetActive(true);
        }

        int lastDir = -1;
        Vector2 smooth = Vector2.zero;

        float smoothFactor = 0.18f;
        float angleThreshold = 25f;
        float deadzone = 0.2f;

        int Quantize8Stable(Vector2 input)
        {
            if(balloonType == balloonTypes.generic || balloonType == balloonTypes.title) return 0; // sin flecha
            if (input.magnitude < deadzone)
                return lastDir;

            // 1. suavizado
            smooth = Vector2.Lerp(smooth, input.normalized, smoothFactor);

            // 2. �ngulo
            float angle = Mathf.Atan2(smooth.y, smooth.x) * Mathf.Rad2Deg;
            angle -= 180;
            if (angle < 0) angle += 360;

            int candidate = Mathf.RoundToInt(angle / 45f) % 8;

            if (lastDir == -1)
            {
                lastDir = candidate;
                return lastDir;
            }

            // 3. �ngulo entre direcciones (en grados)
            float currentAngle = lastDir * 45f;
            float delta = Mathf.DeltaAngle(currentAngle, (candidate * 45f));

            if (Mathf.Abs(delta) > angleThreshold)
            {
                lastDir = candidate;
            }

            return lastDir;
        }

    }
}
