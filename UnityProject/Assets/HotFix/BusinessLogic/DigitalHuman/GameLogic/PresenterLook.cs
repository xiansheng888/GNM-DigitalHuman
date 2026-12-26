using UnityEngine;

namespace DigitalHuman
{
    // Authored parts are serialized with the scene. The original GNM renderer keeps its 68 channels.
    public sealed class PresenterLook : MonoBehaviour
    {
        public Camera lens;
        public Renderer background;
        public SkinnedMeshRenderer head;
        public Material original, skin;
        public GameObject[] classicParts, hair, garments;
        public Transform torso;
        public bool Natural { get; private set; }
        public bool WaistUp { get; private set; }
        int selected;
        MaterialPropertyBlock properties;
        Material backdrop;
        float breathing;
        public void Initialize(int id)
        {
            properties = new MaterialPropertyBlock();
            backdrop = background.material;
            Natural = PlayerPrefs.GetInt("gnm.presenter", 1) == 1;
            WaistUp = Natural && PlayerPrefs.GetInt("gnm.waist", 1) == 1;
            Select(id);
            Frame(1);
        }
        public void Select(int id)
        {
            selected = id;
            head.sharedMaterial = Natural ? skin : original;
            head.GetPropertyBlock(properties);
            properties.SetFloat("_Identity", id);
            head.SetPropertyBlock(properties);
            foreach (var piece in classicParts) piece.SetActive(!Natural);
            for (int i = 0; i < hair.Length; i++)
            {
                hair[i].SetActive(Natural && id == i);
                garments[i].SetActive(Natural && id == i);
            }
        }
        public void ToggleStyle()
        {
            Natural = !Natural;
            PlayerPrefs.SetInt("gnm.presenter", Natural ? 1 : 0);
            WaistUp = Natural && PlayerPrefs.GetInt("gnm.waist", 1) == 1;
            Select(selected);
            if (!Natural) Frame(1);
        }
        public void ToggleFrame()
        {
            if (!Natural) { Natural = true; PlayerPrefs.SetInt("gnm.presenter", 1); Select(selected); }
            WaistUp = !WaistUp;
            PlayerPrefs.SetInt("gnm.waist", WaistUp ? 1 : 0);
        }
        void Frame(float t)
        {
            float size = WaistUp ? .397f : Natural ? .234f : .216f;
            float height = WaistUp ? .104f : .255f;
            if (t < 1 && Mathf.Abs(lens.orthographicSize - size) < .00001f &&
                Mathf.Abs(lens.transform.position.y - height) < .00001f) return;
            lens.orthographicSize = Mathf.Lerp(lens.orthographicSize, size, t);
            var pos = lens.transform.position;
            pos.y = Mathf.Lerp(pos.y, height, t);
            lens.transform.position = pos;
            var bg = background.transform;
            bg.localScale = new Vector3(8 * lens.orthographicSize, 2 * lens.orthographicSize, 1);
            bg.position = new Vector3(0, pos.y, bg.position.z);
            backdrop.SetFloat("_Rise", Mathf.InverseLerp(.234f, .397f, lens.orthographicSize));
        }
        void LateUpdate()
        {
            if (properties == null) return;
            Frame(1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            breathing += Time.unscaledDeltaTime * 1.62f;
            torso.localPosition = new Vector3(0, .0011f * Mathf.Sin(breathing), 0);
        }
    }
}
