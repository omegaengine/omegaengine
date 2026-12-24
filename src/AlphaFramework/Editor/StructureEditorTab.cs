/*
 * Copyright 2006-2026 Bastian Eicher
 *
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this file,
 * You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.IO;
using AlphaFramework.Editor.Properties;
using NanoByte.Common.Controls;
using NanoByte.Common.Storage;
using NanoByte.Common.Undo;
using NanoByte.StructureEditor.WinForms;

namespace AlphaFramework.Editor;

/// <summary>
/// A base class for all editor windows that edit their content using a <see cref="StructureEditor{T}"/>, which also provides the undo-functionality
/// </summary>
/// <typeparam name="TContent">The type of the content being edited.</typeparam>
/// <typeparam name="TEditor">The type of the structure editor used to edit the content.</typeparam>
/// <remarks>
/// Add <see cref="StructureEditor"/> to the tab's controls in the constructor and call <see cref="OpenContent"/> in <see cref="Tab.OnInitialize"/>.
/// All changes to the content must be performed via the structure editor or its command manager to be handled by the undo-system.
/// </remarks>
public abstract class StructureEditorTab<TContent, TEditor> : UndoTab
    where TContent : class
    where TEditor : StructureEditor<TContent>, new()
{
    #region Variables
    /// <summary>
    /// The control used to edit the <see cref="Content"/>. Owns the undo history.
    /// </summary>
    protected readonly TEditor StructureEditor = new();
    #endregion

    #region Properties
    /// <summary>
    /// The content being edited. Only available after <see cref="OpenContent"/> was called.
    /// </summary>
    /// <remarks>Do not hold on to this value, since the content may be replaced as a whole, e.g., by undo/redo or by editing its text representation.</remarks>
    protected TContent Content => StructureEditor.CommandManager.Target!;
    #endregion

    #region Constructor
    // Note: This prevents instantiation without making class abstract
    /// <inheritdoc/>
    protected StructureEditorTab()
    {}
    #endregion

    //--------------------//

    #region Handlers
    /// <summary>
    /// Opens content in the <see cref="StructureEditor"/>. Call this once, after <see cref="Tab._fullPath"/> was set.
    /// </summary>
    protected void OpenContent(TContent content)
    {
        #region Sanity checks
        if (content == null) throw new ArgumentNullException(nameof(content));
        #endregion

        var commandManager = new CommandManager<TContent>(content, _fullPath);
        StructureEditor.Open(commandManager);

        commandManager.UndoEnabledChanged += () => buttonUndo.Enabled = commandManager.UndoEnabled;
        commandManager.RedoEnabledChanged += () => buttonRedo.Enabled = commandManager.RedoEnabled;
        commandManager.TargetUpdated += OnContentChanged;
    }

    /// <summary>
    /// Called after the <see cref="Content"/> was changed, including by undo and redo.
    /// </summary>
    /// <param name="command">The command that was executed or undone to change the content.</param>
    protected virtual void OnContentChanged(IUndoCommand command) => OnChange();

    /// <inheritdoc/>
    protected override void OnCommitInput()
    {
        base.OnCommitInput();

        // Make sure the user is asked before invalid input is discarded
        if (!StructureEditor.TryCommitPendingChanges()) Changed = true;
    }

    /// <summary>
    /// Applies pending input and then saves the content using <see cref="OnSaveContent"/>. Keeps the undo history.
    /// </summary>
    /// <exception cref="OperationCanceledException">There is invalid input, which the user has been informed about, or <see cref="OnSaveContent"/> was canceled.</exception>
    protected sealed override void OnSaveFile()
    {
        if (!StructureEditor.TryCommitPendingChanges())
        {
            Msg.Inform(this, Resources.InvalidInput, MsgSeverity.Warn);
            throw new OperationCanceledException();
        }

        OnSaveContent();

        base.OnSaveFile();
    }

    /// <summary>
    /// Called to write the <see cref="Content"/> to <see cref="Tab._fullPath"/>, after pending input was applied. Saves as XML by default.
    /// </summary>
    /// <exception cref="IOException">There was a problem writing the file.</exception>
    /// <exception cref="UnauthorizedAccessException">Write access to the file was denied.</exception>
    /// <exception cref="InvalidOperationException">The content could not be serialized.</exception>
    /// <exception cref="OperationCanceledException">The content was not saved, e.g., because the user chose not to. The user is not informed any further.</exception>
    protected virtual void OnSaveContent() => Content.SaveXml(_fullPath);

    /// <inheritdoc/>
    protected override void OnDelete() => StructureEditor.Remove();
    #endregion

    //--------------------//

    #region Undo
    /// <inheritdoc/>
    public override void Undo() => StructureEditor.Undo();
    #endregion

    #region Redo
    /// <inheritdoc/>
    public override void Redo() => StructureEditor.Redo();
    #endregion
}
