/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System.Collections.Generic;
using System.Windows.Forms;

namespace OmegaGUI.Render;

/// <summary>
/// Decides which key messages controls for entering text keep to themselves, rather than letting them trigger hotkeys or reach the application.
/// </summary>
/// <remarks>Shared by all controls, because a key may be released after its control has lost the focus or has been hidden, disabled or removed.</remarks>
internal sealed class TextKeyCapture
{
    /// <summary>
    /// The keys whose press was captured, and whose release therefore has to be too.
    /// </summary>
    private readonly HashSet<Keys> _pressed = [];

    /// <summary>
    /// Handles a key being pressed in a control for entering text.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="isRepeat"><c>true</c> if the key was already down before.</param>
    /// <returns><c>true</c> if the message should not be passed on.</returns>
    public bool KeyDown(Keys key, bool isRepeat)
    {
        // A key that was already held when the control got the focus still belongs to whatever has been handling it so far
        if (isRepeat) return _pressed.Contains(key);

        if (!IsTextKey(key)) return false;
        _pressed.Add(key);
        return true;
    }

    /// <summary>
    /// Indicates whether a key's press was captured and it has not been released yet.
    /// </summary>
    public bool IsCaptured(Keys key) => _pressed.Contains(key);

    /// <summary>
    /// Forgets about a specific key. To be called whenever a key is newly pressed, since an earlier release may have gone to another window.
    /// </summary>
    public void Forget(Keys key) => _pressed.Remove(key);

    /// <summary>
    /// Handles a key being released, regardless of which control has the focus by then.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns><c>true</c> if the message should not be passed on.</returns>
    public bool KeyUp(Keys key) => _pressed.Remove(key);

    /// <summary>
    /// Forgets about all pressed keys. To be called when the application is deactivated, since their release goes elsewhere.
    /// </summary>
    public void Reset() => _pressed.Clear();

    /// <summary>
    /// Indicates whether a key enters or edits text. Keys such as Return, Escape, Tab and the function keys do not, so they still work as hotkeys.
    /// </summary>
    private static bool IsTextKey(Keys key) => key
        is Keys.Space or Keys.Back or Keys.Insert or Keys.Delete
        or Keys.Home or Keys.End or Keys.Left or Keys.Right or Keys.Up or Keys.Down
        or (>= Keys.D0 and <= Keys.D9)
        or (>= Keys.A and <= Keys.Z)
        or (>= Keys.NumPad0 and <= Keys.Divide)
        or (>= Keys.OemSemicolon and <= Keys.OemBackslash) // Punctuation and layout-specific letters
        or Keys.ProcessKey or Keys.Packet; // Input method editors and simulated Unicode input
}
