using TMPro;
using UnityEngine;

namespace LetterPlatformer.UI
{
    /// <summary>A gentle per-letter bob and rock for a big heading (the "complete" card), so it isn't dead still.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class TextWave : MonoBehaviour
    {
        public float Height = 6f, Degrees = 3f, Speed = 2.6f;
        private TMP_Text _text;

        private void Awake() => _text = GetComponent<TMP_Text>();

        private void OnDisable()
        {
            if (_text != null) _text.ForceMeshUpdate();
        }

        private void LateUpdate()
        {
            if (_text == null || string.IsNullOrEmpty(_text.text)) return;
            _text.ForceMeshUpdate();
            TMP_TextInfo info = _text.textInfo;
            float t = Time.unscaledTime * Speed;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                if (!c.isVisible) continue;
                Vector3[] v = info.meshInfo[c.materialReferenceIndex].vertices;
                int k = c.vertexIndex;
                Vector3 mid = (v[k] + v[k + 2]) * 0.5f;
                float phase = t + i * 0.7f;
                Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Sin(phase * 0.8f) * Degrees);
                Vector3 lift = new Vector3(0f, Mathf.Sin(phase) * Height, 0f);
                for (int j = 0; j < 4; j++) v[k + j] = mid + rot * (v[k + j] - mid) + lift;
            }
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
                _text.UpdateGeometry(info.meshInfo[m].mesh, m);
            }
        }
    }
}
