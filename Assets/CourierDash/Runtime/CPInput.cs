using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CourierDash.City
{
    public struct CPInputFrame
    {
        public Vector2 move, mouse, stick;
        public bool sprint, jump, jumpHeld, dash, interact, pause, retry, boost, menuClick, cameraToggle;
        public Vector2 pointer;
        public bool roll, rollHeld;
        public bool menuUp, menuDown, menuLeft, menuRight, confirm, back;
        public float zoom;
    }

    public static class CPInput
    {
        public static CPInputFrame Read()
        {
            CPInputFrame f = new CPInputFrame();
#if ENABLE_INPUT_SYSTEM
            Keyboard k = Keyboard.current; Mouse m = Mouse.current; Gamepad g = Gamepad.current;
            if (k != null)
            {
                f.move.x = ((k.dKey.isPressed || k.rightArrowKey.isPressed) ? 1 : 0) - ((k.aKey.isPressed || k.leftArrowKey.isPressed) ? 1 : 0);
                f.move.y = ((k.wKey.isPressed || k.upArrowKey.isPressed) ? 1 : 0) - ((k.sKey.isPressed || k.downArrowKey.isPressed) ? 1 : 0);
                // Action keys come from CPBindings, the player can change them on the Controls page.
                f.sprint = k[CPBindings.Get(CPAction.Sprint)].isPressed;
                f.jump = k[CPBindings.Get(CPAction.Jump)].wasPressedThisFrame;
                f.jumpHeld = k[CPBindings.Get(CPAction.Jump)].isPressed;
                f.dash = k[CPBindings.Get(CPAction.Dash)].wasPressedThisFrame;
                f.boost = k[CPBindings.Get(CPAction.Boost)].wasPressedThisFrame;
                f.cameraToggle = k[CPBindings.Get(CPAction.Camera)].wasPressedThisFrame;
                f.roll = k.leftCtrlKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame;
                f.rollHeld = k.leftCtrlKey.isPressed || k.cKey.isPressed;
                f.interact = k[CPBindings.Get(CPAction.Interact)].wasPressedThisFrame;
                f.pause = k.escapeKey.wasPressedThisFrame;
                f.retry = k[CPBindings.Get(CPAction.Retry)].wasPressedThisFrame;
                f.menuUp = k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame;
                f.menuDown = k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame;
                f.menuLeft = k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame;
                f.menuRight = k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame;
                f.confirm = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                f.back = k.backspaceKey.wasPressedThisFrame;
            }
            if (m != null)
            {
                // x1.2 keeps the same mouse speed as the old Input Manager (axis 0.1 x 12).
                f.mouse = m.delta.ReadValue() * 1.2f; f.zoom = m.scroll.ReadValue().y / 120f;
                f.pointer = m.position.ReadValue(); f.menuClick = m.leftButton.wasPressedThisFrame;
                f.dash |= m.rightButton.wasPressedThisFrame;
            }
            if (g != null)
            {
                Vector2 stickMove = g.leftStick.ReadValue();
                if (stickMove.sqrMagnitude > f.move.sqrMagnitude) f.move = stickMove;
                f.stick = g.rightStick.ReadValue();
                f.sprint |= g.leftShoulder.isPressed;
                f.jump |= g.buttonSouth.wasPressedThisFrame;
                f.jumpHeld |= g.buttonSouth.isPressed;
                f.roll |= g.buttonEast.wasPressedThisFrame;
                f.rollHeld |= g.buttonEast.isPressed;
                f.interact |= g.buttonWest.wasPressedThisFrame;
                f.dash |= g.rightShoulder.wasPressedThisFrame;
                f.boost |= g.buttonNorth.wasPressedThisFrame;
                f.cameraToggle |= g.rightStickButton.wasPressedThisFrame;
                f.pause |= g.startButton.wasPressedThisFrame;
                f.retry |= g.selectButton.wasPressedThisFrame;
                f.menuUp |= g.dpad.up.wasPressedThisFrame;
                f.menuDown |= g.dpad.down.wasPressedThisFrame;
                f.menuLeft |= g.dpad.left.wasPressedThisFrame;
                f.menuRight |= g.dpad.right.wasPressedThisFrame;
                f.confirm |= g.buttonSouth.wasPressedThisFrame;
                f.back |= g.buttonEast.wasPressedThisFrame;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            f.move.x = ((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) ? 1 : 0) - ((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) ? 1 : 0);
            f.move.y = ((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1 : 0) - ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1 : 0);
            f.mouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 12f;
            f.zoom = Input.mouseScrollDelta.y;
            f.sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            f.jump = Input.GetKeyDown(KeyCode.Space);
            f.jumpHeld = Input.GetKey(KeyCode.Space);
            f.dash = Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(1);
            f.boost = Input.GetKeyDown(KeyCode.F);
            f.cameraToggle = Input.GetKeyDown(KeyCode.V);
            f.pointer = Input.mousePosition; f.menuClick = Input.GetMouseButtonDown(0);
            f.roll = Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.C);
            f.rollHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            f.interact = Input.GetKeyDown(KeyCode.E);
            f.pause = Input.GetKeyDown(KeyCode.Escape);
            f.retry = Input.GetKeyDown(KeyCode.R);
            f.menuUp = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
            f.menuDown = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
            f.menuLeft = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
            f.menuRight = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
            f.confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            f.back = Input.GetKeyDown(KeyCode.Backspace);
#endif
            f.move = Vector2.ClampMagnitude(f.move, 1f);
            return f;
        }
    }

    public enum CPAction { Jump, Sprint, Dash, Boost, Interact, Camera, Retry }

    // Keys of the main actions. The player can change them on the Controls page, they are saved in PlayerPrefs.
    // Movement (WASD / arrows), Esc, Enter and Backspace stay fixed, they also move through the menus.
    public static class CPBindings
    {
        const string Prefix = "DeliveryDash.v7.Bind.";
        static readonly string[] DefaultLabels = { "Space", "Shift", "Q", "F", "E", "V", "R" };

#if ENABLE_INPUT_SYSTEM
        static readonly Key[] Defaults = { Key.Space, Key.LeftShift, Key.Q, Key.F, Key.E, Key.V, Key.R };
        static readonly Key[] Fixed = { Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.Escape, Key.Enter, Key.NumpadEnter, Key.Backspace };
        static Key[] keys;

        public static Key Get(CPAction action)
        {
            Load();
            return keys[(int)action];
        }

        public static bool CanUse(Key key)
        {
            return key != Key.None && System.Array.IndexOf(Fixed, key) < 0;
        }

        public static void Set(CPAction action, Key key)
        {
            if (!CanUse(key)) return;
            Load();
            // If another action already has this key, the two actions swap keys.
            for (int i = 0; i < keys.Length; i++)
                if (keys[i] == key) keys[i] = keys[(int)action];
            keys[(int)action] = key;
            Save();
        }

        public static void ResetAll()
        {
            keys = (Key[])Defaults.Clone();
            Save();
        }

        public static bool IsDefault()
        {
            Load();
            for (int i = 0; i < keys.Length; i++) if (keys[i] != Defaults[i]) return false;
            return true;
        }

        public static string Label(CPAction action)
        {
            return Label(Get(action));
        }

        public static string Label(Key key)
        {
            switch (key)
            {
                case Key.LeftShift: case Key.RightShift: return "Shift";
                case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                case Key.LeftAlt: case Key.RightAlt: return "Alt";
                case Key.Space: return "Space";
                case Key.CapsLock: return "Caps";
            }
            string name = key.ToString();
            if (name.StartsWith("Digit")) return name.Substring(5);
            if (name.StartsWith("Numpad")) return "Num" + name.Substring(6);
            return name;
        }

        static void Load()
        {
            if (keys != null) return;
            keys = new Key[Defaults.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                Key key = (Key)PlayerPrefs.GetInt(Prefix + (CPAction)i, (int)Defaults[i]);
                keys[i] = CanUse(key) ? key : Defaults[i];
            }
        }

        static void Save()
        {
            for (int i = 0; i < keys.Length; i++) PlayerPrefs.SetInt(Prefix + (CPAction)i, (int)keys[i]);
            PlayerPrefs.Save();
        }
#else
        public static string Label(CPAction action) { return DefaultLabels[(int)action]; }
        public static bool IsDefault() { return true; }
        public static void ResetAll() { }
#endif
    }
}
