using BoardItems.Characters;
using System.Collections.Generic;
using UI;
using UI.MainApp;
using UnityEngine;

namespace BoardItems
{
    public class ItemInScene : MonoBehaviour
    {
        [SerializeField] ItemInScene mirror;
        public ItemData data;
        public Rigidbody2D rb;
        [SerializeField] Collider2D collider;
        // [SerializeField] List<Collider2D> colliders;
        [SerializeField] SpriteRenderer sprite;
        ItemInSceneAnims anims;
        public bool itemInsideContainer; // si el item esta dentro de un objeto compuesto

        private void Awake() {
            rb = GetComponent<Rigidbody2D>();

            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody2D>();

            rb.constraints = RigidbodyConstraints2D.FreezeAll;

            if (collider == null)
                collider = GetComponent<Collider2D>();

            if (sprite == null)
                sprite = GetComponentInChildren<SpriteRenderer>();

            //print("ItemInScene Init " + gameObject.name);
        }
        private void Start() {
            if (GetComponent<BoardItemManager>() != null) return;// "Object inside an other object";

            if (data != null)
                SetColor(data.colorName);
        }
        public void Appear(float offsetY = 8) {
            Vector3 from = data.position;
            from.y -= offsetY;
            transform.localPosition = from;
        }
        public void AppearAction() {
            if (anims == null)
                anims = gameObject.AddComponent<ItemInSceneAnims>();

            anims.Appear(data);
        }
        public void SetCollider(bool isOn) {
            if (collider == null)
                collider = GetComponent<Collider2D>();
            if (collider != null)
                collider.enabled = isOn;
        }
        public void RotateSetValue(float v) {
            float newAngle = transform.localEulerAngles.z + v;
            data.rotation = new Vector3(0, 0, newAngle);
            transform.localEulerAngles = data.rotation;
            //AudioManager.Instance.sfxManager.SetPitch((newAngle % 360) * 0.0056f);
        }

        public void SetRotationValue(float angle) {
            data.rotation = new Vector3(0, 0, angle);
            transform.localEulerAngles = data.rotation;
        }

        public void FlipX() {
            data.flipX = !data.flipX;
            if (data.flipX)
                transform.localScale = new Vector3(data.scale.x * -1, data.scale.y, data.scale.z);
            else
                transform.localScale = new Vector3(data.scale.x, data.scale.y, data.scale.z);
        }

        public void ScaleSetValue(float v) {
            print("ScaleSetValue " + v + transform.gameObject.name);
            float nenewValue = Mathf.Min(transform.localScale.x + (v / 100), Data.Instance.settings.maxScale);
            if (nenewValue < -1 * Data.Instance.settings.maxScale)
                nenewValue = -1 * Data.Instance.settings.maxScale;
            else if (nenewValue > Data.Instance.settings.maxScale)
                nenewValue = Data.Instance.settings.maxScale;

#if !UNITY_WEBGL && !UNITY_EDITOR
        else if ((nenewValue > -1 * Data.Instance.settings.minScale) && (nenewValue <= 0))
            nenewValue = Data.Instance.settings.minScale;
        else if ((nenewValue < Data.Instance.settings.minScale) && (nenewValue >= 0))
            nenewValue = Data.Instance.settings.minScale;
#endif

            data.scale = new Vector3(nenewValue, nenewValue, 1);
            if (data.flipX)
                transform.localScale = new Vector3(data.scale.x * -1, data.scale.y, data.scale.z);
            else
                transform.localScale = data.scale;
            // AudioManager.Instance.sfxManager.SetPitch(Data.Instance.settings.maxScale - Mathf.Abs(nenewValue));
        }
        // Smallest scale of the handles: just before the item disappears (0 would collapse it)
        public const float minHandleScale = 0.01f;
        // Sets the scale (keeping its sign). No maximum
        public void SetScaleValue(float value) {
            float sign = value < 0 ? -1 : 1;
            float abs = Mathf.Max(Mathf.Abs(value), minHandleScale);
            float newValue = abs * sign;
            data.scale = new Vector3(newValue, newValue, 1);
            if (data.flipX)
                transform.localScale = new Vector3(data.scale.x * -1, data.scale.y, data.scale.z);
            else
                transform.localScale = data.scale;
        }
        float timer;
        public void StartBeingDrag() {
            SetBorders(true);
            timer = Time.time;
            print("StartBeingDrag");
            rb = gameObject.GetComponent<Rigidbody2D>();

            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody2D>();

            rb.constraints = RigidbodyConstraints2D.FreezeAll;
            rb.isKinematic = true;

            if (collider != null)
                collider.enabled = false;
            SetCollider(true);

            //if(bpOver != null)
            //    Events.OnNewBodyPartSelected(bpOver);
        }
        public void StopBeingDrag() {
            SetBorders(false);
            rb.isKinematic = false;
            collider.enabled = true;
            print("StopBeingDrag");
        }
        public void SetPos(Vector3 pos, bool snap = false) {
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        }
        public void SetPosByData() {
            transform.localPosition = data.position;
        }
        public void SetColor(PalettesManager.colorNames name) {
            if (sprite == null) return;
            // print("SetColor item in scene " + name + " sprite: " + sprite + " data.colorName " + data.colorName);
            data.colorName = name;
            List<Color> allColors = Data.Instance.palettesManager.GetColorsByName(name);

            sprite.color = allColors[0];
        }
        public bool IsBeingUse() {
            return data.part != CharacterPartsHelper.parts.none;
        }
        public bool IsInActiveBodyPart(BodyPart bodyPart) {
            if ((int)bodyPart.part == (int)UIManager.Instance.zoomManager.currentZoom)
                return true;
            return false;
        }
        public bool IsOverBodyPart() {
            if (bpOver != null)
                return true;
            return false;
        }
        public void InitItemInPart(BodyPart bpEnter) {
            data.SetContainer(bpEnter);
            data.SetCharacterPart(bpEnter.part);
            bpOver = bpEnter;
        }
        [SerializeField] BodyPart bpOver;
        void OnTriggerEnter2D(Collider2D collision) {
            BodyPart bpEnter = collision.gameObject.GetComponent<BodyPart>();
            if (bpEnter.part != data.part) return;
            if (bpOver == null) {
                InitItemInPart(bpEnter);
            }
        }
        void OnTriggerExit2D(Collider2D collision) {
            if (timer + 0.01f > Time.time) return;
            BodyPart bpExit = collision.GetComponent<BodyPart>();
            if (bpExit.part != data.part) return;
            bpOver = null;
        }
        public ItemInScene GetMirror() { return mirror; }
        public void SetMirror(ItemInScene mirrored) {
            mirror = mirrored;
        }

        Animation anim;
        BordersCreator borders;
        public void SetTools(bool isOn, AnimationClip clip = null) {
            SetBorders(isOn, isOn);
        }
        // Corner handle under screenPos, -1: none (see BordersCreator.GetHandleAt)
        public int GetHandleAt(Vector2 screenPos, Camera cam) {
            return borders == null ? -1 : borders.GetHandleAt(screenPos, cam);
        }
        // World position of the corner of a handle (see BordersCreator.GetCorner)
        public Vector3 GetHandleCorner(int i) {
            return borders.GetCorner(i);
        }
        // Round handles: rotate mode. Square: scale mode
        public void SetHandlesRound(bool round) {
            if (borders != null)
                borders.SetHandlesRound(round);
        }
        void SetBorders(bool isOn, bool withHandles = false) {
            if (!UIManager.Instance.inputManager.groupOn) {
                Events.SetTools(isOn);
                print("Events.SetTools " + isOn);
                if (borders == null) {
                    borders = gameObject.AddComponent<BordersCreator>();
                    if (GetComponent<BoardItemManager>())
                        borders.Init(GetComponent<BoxCollider2D>());
                    else
                        borders.Init(sprite);
                }

                borders.Show(isOn);
                borders.ShowHandles(isOn && withHandles);
            }
        }

        int[] penta = {  -12, -10, -7, -5, -3};
        AudioSource audioSource;
        public void SetAudioForCascade(int index) {
            if (audioSource == null) 
                audioSource = gameObject.AddComponent<AudioSource>();
            
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = AudioManager.Instance.sfx;
            AudioClip clip = Resources.Load<AudioClip>("hit");
            audioSource.clip = clip;
            
            //Debug.Log($"# SetAudioForCascade {(audioSource.clip == null)} Index: {index}");
            int pitch = penta[index % penta.Length];            
            if (pitch >= 0)
                audioSource.pitch = 1 * AudioManager.Instance.pitchSteps[System.Math.Abs(pitch)] + (index / penta.Length);
            else
                audioSource.pitch = (1 + (index / penta.Length)) / AudioManager.Instance.pitchSteps[System.Math.Abs(pitch)];
            audioSource.volume = Mathf.Max(0.05f,(0.5f - (index*0.02f)) + Random.Range(-0.05f, 0.05f));
       //     Debug.Log($"# Pitch: {audioSource.pitch} Volume: {audioSource.volume}");
        }

        public void PlayAudioForCascade() {
            if (!audioSource.isPlaying && AudioManager.Instance.IsVoiceRoom()) {
                //audioSource.volume = 1f * (0.15f + Random.Range(-0.05f, 0.05f));
                //audioSource.pitch = 0.75f + Random.Range(-0.25f, 0.25f);
                audioSource.Play();
                //Debug.Log($"# PlayAudioForCascade {(audioSource.clip == null)}");
                if (audioSource.clip != null)
                    AudioManager.Instance.VoiceCount(audioSource.clip.length);
            }
        }

    }
}
