using System.Collections.Generic;
using LetterPlatformer.Sim;
using Unity.Cinemachine;
using UnityEngine;

namespace LetterPlatformer.Game
{
    /// <summary>
    /// One fixed CinemachineCamera per screen of the level. The screen the player is in gets top priority, so the brain
    /// slides between screens with its default blend. Level loads cut instantly.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public const float SlideSeconds = 0.5f;

        private readonly Dictionary<Vector2Int, CinemachineCamera> _cams = new Dictionary<Vector2Int, CinemachineCamera>();
        private CinemachineBrain _brain;
        private Camera _camera;
        private Vector2Int _active;
        private int _cutFrames;
        private Vector2Int _screen = new Vector2Int(LevelData.ScreenWidth, LevelData.ScreenHeight);

        public Vector2Int Active => _active;
        public Camera Camera => _camera;

        /// <summary>
        /// Hand the camera to someone else (the level editor pans and zooms it). Turning it back off cuts to the active
        /// screen.
        /// </summary>
        public bool FreeCamera
        {
            get => _brain != null && !_brain.enabled;
            set
            {
                if (_brain == null || _brain.enabled == !value) return;
                _brain.enabled = !value;
                if (!value) Activate(_active, cut: true);
            }
        }

        /// <summary>The orthographic size that fits one screen in the view.</summary>
        public float ScreenOrthoSize => OrthoSize();

        public void Init(Camera cam)
        {
            _camera = cam;
            _brain = cam.GetComponent<CinemachineBrain>();
            if (_brain == null) _brain = cam.gameObject.AddComponent<CinemachineBrain>();
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, SlideSeconds);
            _brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            _brain.IgnoreTimeScale = true;
        }

        public void Build(LevelData level, Vector2Int start)
        {
            foreach (var c in _cams.Values) if (c != null) Destroy(c.gameObject);
            _cams.Clear();
            _screen = new Vector2Int(level.ScreenW, level.ScreenH);
            LookAt(null);
            for (int sy = 0; sy < level.ScreensY; sy++)
            for (int sx = 0; sx < level.ScreensX; sx++)
            {
                var go = new GameObject($"Screen {sx},{sy}");
                go.transform.SetParent(transform, false);
                Vector2 c = level.ScreenCenter(sx, sy);
                go.transform.position = new Vector3(c.x, c.y, -10f);
                var cam = go.AddComponent<CinemachineCamera>();
                cam.Lens = new LensSettings { OrthographicSize = OrthoSize(), NearClipPlane = 0.1f, FarClipPlane = 100f };
                cam.Priority = 0;
                _cams[new Vector2Int(sx, sy)] = cam;
            }
            Activate(start, cut: true);
        }

        public void Activate(Vector2Int screen, bool cut)
        {
            _active = screen;
            foreach (var kv in _cams) kv.Value.Priority = kv.Key == screen ? 20 : 0;
            if (cut && _brain != null)
            {
                _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
                _cutFrames = 2;
                if (_cams.TryGetValue(screen, out var cam) && _camera != null && !FreeCamera)
                {
                    _camera.transform.position = cam.transform.position;
                    _camera.orthographicSize = OrthoSize();
                }
            }
        }

        private CinemachineCamera _look;

        /// <summary>
        /// Cut-scenes: glide to centre on <paramref name="point"/> (world units), or back to the active screen with null.
        /// </summary>
        public void LookAt(Vector2? point)
        {
            if (point == null)
            {
                if (_look != null) _look.Priority = -1;
                return;
            }
            if (_look == null)
            {
                var go = new GameObject("Look");
                go.transform.SetParent(transform, false);
                _look = go.AddComponent<CinemachineCamera>();
                _look.Lens = new LensSettings { OrthographicSize = OrthoSize(), NearClipPlane = 0.1f, FarClipPlane = 100f };
            }
            _look.transform.position = new Vector3(point.Value.x, point.Value.y, -10f);
            _look.Priority = 30;
        }

        public bool Looking => _look != null && _look.Priority > 0;

        public Vector3 ScreenPosition(Vector2Int screen) =>
            _cams.TryGetValue(screen, out var c) ? c.transform.position : Vector3.zero;

        private float OrthoSize()
        {
            float aspect = _camera != null && _camera.pixelHeight > 0 ? _camera.aspect : 16f / 9f;
            return Mathf.Max(_screen.y * 0.5f, _screen.x * 0.5f / aspect);
        }

        private void LateUpdate()
        {
            if (_cutFrames > 0 && --_cutFrames == 0 && _brain != null)
                _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, SlideSeconds);
            float size = OrthoSize();
            if (_look != null)
            {
                LensSettings ll = _look.Lens;
                if (!Mathf.Approximately(ll.OrthographicSize, size)) { ll.OrthographicSize = size; _look.Lens = ll; }
            }
            foreach (var c in _cams.Values)
            {
                LensSettings lens = c.Lens;
                if (!Mathf.Approximately(lens.OrthographicSize, size))
                {
                    lens.OrthographicSize = size;
                    c.Lens = lens;
                }
            }
        }
    }
}
