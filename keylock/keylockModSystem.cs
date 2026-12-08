using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace keylock;

public class keylockModSystem : ModSystem
{
    private const string HotKeyCode = "keylockertoggle";

    private ICoreClientAPI capi;
    private readonly List<GlKeys> lockedKeys = new();
    private const GlKeys toggleKey = GlKeys.F8;

    // Reused for the chat message, so building it only allocates the final string
    private readonly StringBuilder keyNames = new(64);

    public override bool ShouldLoad(EnumAppSide forSide)
    {
        // Only load this mod on the client side
        return forSide == EnumAppSide.Client;
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        this.capi = api;
        api.Logger.Audit("Starting keylock client side");

        // Register the toggle hotkey (F8 by default; players can rebind it)
        api.Input.RegisterHotKey(HotKeyCode, Lang.Get("keylock:key_description"), toggleKey,
            HotkeyType.CharacterControls);
        api.Input.SetHotKeyHandler(HotKeyCode, OnToggleKeyLock);

        // Every 20 ms, press the locked keys again
        api.Event.RegisterGameTickListener(OnGameTick, 20);

        // Show startup message with the toggle's current binding, which may not be F8
        var actualKey = api.Input.GetHotKeyByCode(HotKeyCode);

        api.ShowChatMessage(Lang.Get("keylock:loaded_msg", actualKey.CurrentMapping));
    }

    private bool OnToggleKeyLock(KeyCombination comb)
    {
        // Release the locked keys. Each tick has been setting them pressed,
        // so without this they would stay pressed after unlocking.
        var keyState = capi.Input.KeyboardKeyState;
        foreach (var key in lockedKeys)
        {
            capi.Logger.Audit($"Releasing key: {key}");
            keyState[(int)key] = false;
        }
        var hadLockedKeys = lockedKeys.Count > 0;
        lockedKeys.Clear();
        keyNames.Clear();

        // The toggle can be rebound, so skip the keys of its current binding
        var mapping = capi.Input.GetHotKeyByCode(HotKeyCode).CurrentMapping;

        // Lock every key that is currently held down
        var keyStateRaw = capi.Input.KeyboardKeyStateRaw;
        for (int i = 0; i < keyStateRaw.Length; i++)
        {
            if (keyStateRaw[i] && !IsToggleKey(i, mapping))
            {
                GlKeys key = (GlKeys)i;
                lockedKeys.Add(key);
                keyNames.Append(' ').Append(GlKeyNames.ToString(key));
            }
        }

        if (keyNames.Length > 0)
        {
            capi.ShowChatMessage(Lang.Get("keylock:locked_msg", keyNames.ToString()));
        }
        else if (hadLockedKeys)
        {
            capi.ShowChatMessage(Lang.Get("keylock:unlocked_msg"));
        }

        return true;
    }

    // True if the key is part of the toggle's binding, modifiers included.
    // Plain comparisons, so nothing is allocated.
    // Note: a modifier in the binding is never locked, even if it was also held for
    // another reason (e.g. with Ctrl+F9, Ctrl held for sprinting is not locked).
    // Use a binding without that modifier to lock it.
    private static bool IsToggleKey(int key, KeyCombination mapping)
    {
        if (key == mapping.KeyCode || key == mapping.SecondKeyCode) return true;
        if (mapping.Ctrl  && (key == (int)GlKeys.ControlLeft || key == (int)GlKeys.ControlRight)) return true;
        if (mapping.Shift && (key == (int)GlKeys.ShiftLeft   || key == (int)GlKeys.ShiftRight))   return true;
        if (mapping.Alt   && (key == (int)GlKeys.AltLeft     || key == (int)GlKeys.AltRight))     return true;
        return false;
    }

    private void OnGameTick(float dt)
    {
        // Early exit if no keys are locked
        if (lockedKeys.Count == 0) return;

        // Keep every locked key pressed. The array is read once per tick, and an
        // index loop over the list does no enumerator bookkeeping.
        var keyState = capi.Input.KeyboardKeyState;
        for (int i = 0; i < lockedKeys.Count; i++)
        {
            keyState[(int)lockedKeys[i]] = true;
        }
    }

    public override void Dispose()
    {
        // Clear locked keys when mod is unloaded
        lockedKeys.Clear();
    }
}
