using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace keylock;

public class keylockModSystem : ModSystem
{
    private ICoreClientAPI capi;
    private Dictionary<GlKeys, bool> lockedKeys = new Dictionary<GlKeys, bool>();
    private GlKeys toggleKey = GlKeys.F8;

    public override bool ShouldLoad(EnumAppSide forSide)
    {
        // Only load this mod on the client side
        return forSide == EnumAppSide.Client;
    }
    
    public override void StartClientSide(ICoreClientAPI api)
    {
        this.capi = api;
        api.Logger.Audit("Starting keylock client side");

        // Register a hotkey for toggling key lock state with improved registration
        api.Input.RegisterHotKey("keylockertoggle", Lang.Get("keylock:key_description"), toggleKey, 
            HotkeyType.CharacterControls);
        api.Input.SetHotKeyHandler("keylockertoggle", OnToggleKeyLock);
        
        // Register for game tick to simulate locked keys being pressed
        api.Event.RegisterGameTickListener(OnGameTick, 20);
        
        // Show startup message to confirm mod is loaded (use the actual registered key)
        var actualKey = api.Input.GetHotKeyByCode("keylockertoggle");

        api.ShowChatMessage(Lang.Get("keylock:loaded_msg", actualKey.CurrentMapping));
    }

    private bool OnToggleKeyLock(KeyCombination comb)
    {   
        // Walk through any locked keys and depress them; otherwise, the key will never
        // get unlocked because the walk through pressed keys will already show them as pressed
        foreach (var key in lockedKeys.Keys)
        {
            capi.Logger.Audit($"Depressing key: {key}");
            capi.Input.KeyboardKeyState[(int)key] = false;
        }
        var hadLockedKeys = lockedKeys.Count > 0;
        lockedKeys.Clear();
        
        // The toggle can be rebound, so skip the keys of its current binding
        var mapping = capi.Input.GetHotKeyByCode("keylockertoggle").CurrentMapping;

        // Find any keys currently being pressed; they need to be locked
        var keyString = "";
        for (int i = 0; i < capi.Input.KeyboardKeyStateRaw.Length; i++)
        {
            if (capi.Input.KeyboardKeyStateRaw[i] && !IsToggleKey(i, mapping))
            {
                GlKeys key = (GlKeys)i;
                lockedKeys[key] = true;
                keyString += " " + GlKeyNames.ToString(key);
            }
        }

        if (keyString != "")
        {
            capi.ShowChatMessage(Lang.Get("keylock:locked_msg", keyString));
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

        // Simulate key presses for all locked keys
        foreach (var key in lockedKeys.Keys)
        {
            capi.Input.KeyboardKeyState[(int)key] = true;
        }
    }

    public override void Dispose()
    {
        // Clear locked keys when mod is unloaded
        lockedKeys.Clear();
    }
}