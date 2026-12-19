using BepInEx;
using UnityEngine;

namespace AntiCrash
{
    internal static class Gui
    {
        private const KeyCode ToggleKey = KeyCode.F6;

        private static bool _visible = false;
        private static bool _cursorApplied;
        private static Rect _window = new Rect(40, 40, 220, 0);
        private static bool _rectInit;

        public static void Update()
        {
            var input = UnityInput.Current;
            if (input != null && input.GetKeyDown(ToggleKey))
                _visible = !_visible;

            if (_visible != _cursorApplied)
            {
                ApplyCursor(_visible);
                _cursorApplied = _visible;
            }
        }

        private static void ApplyCursor(bool free)
        {
            try
            {
                Cursor.visible = free;
                Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            }
            catch { }
        }

        public static void Draw()
        {
            if (!_visible)
                return;

            if (!_rectInit)
            {
                _window.height = 110;
                _rectInit = true;
            }

            GUI.color = Color.white;
            _window = GUI.Window(0xAC71, _window, DrawWindow, "AntiCrash");
        }

        private static void DrawWindow(int id)
        {
            bool enabled = Plugin.EnabledConfig.Value;
            bool newEnabled = GUILayout.Toggle(enabled, "  Anti-Crash Enabled");
            if (newEnabled != enabled)
            {
                Plugin.EnabledConfig.Value = newEnabled;
                Core.Enabled = newEnabled;
            }

            GUILayout.Label("F6 to close", new GUIStyle(GUI.skin.label) { fontSize = 10, normal = { textColor = Color.gray } });

            GUI.DragWindow();
        }
    }
}
