using System.Windows.Forms;

namespace PdnKeyMapper;

internal sealed record ToolBinding(Type ToolType, string Name, Keys DefaultShortcut, bool SkipIfActive)
{
	public string Id => "Tool." + ToolType.FullName;
}

internal sealed class ToolKeybinds : IMessageFilter
{
	private const int KeyDownMessage = 0x0100;
	private const int SystemKeyDownMessage = 0x0104;
	private const int CycleTimeoutMilliseconds = 2000;
	private readonly Lazy<ToolBinding[]> _tools = new(PdnInternal.GetTools);
	private Dictionary<string, Keys> _overrides = new();
	private Dictionary<Keys, ToolBinding[]> _affectedKeys = new();
	private Keys _lastKey;
	private long _lastSwitch;

	internal static bool IsToolId(string id) => id.StartsWith("Tool.", StringComparison.Ordinal);

	internal static bool IsValidShortcut(Keys keys)
	{
		return keys == Keys.None || ToolStripManager.IsValidShortcut(keys) || IsLetterOrDigit(keys & Keys.KeyCode);
	}

	private static bool IsLetterOrDigit(Keys keyCode) => keyCode is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9;

	internal KeybindAction GetToolsRow()
	{
		var rows = _tools.Value.Select(tool => new KeybindAction(tool.Name, tool.Id, [])
		{
			Shortcut = _overrides.GetValueOrDefault(tool.Id, tool.DefaultShortcut)
		}).ToArray();
		return new KeybindAction(PdnInternal.PdnResourcesGetString("MainToolBarForm.Text"), null, rows);
	}

	internal void UpdateBindings(IReadOnlyDictionary<string, string> config)
	{
		var overrides = new Dictionary<string, Keys>();
		var affected = new HashSet<Keys>();
		foreach (var tool in _tools.Value)
		{
			if (!config.TryGetValue(tool.Id, out var value) || !KeybindManager.TryParseKeys(value, out var shortcut) ||
			    !IsValidShortcut(shortcut) || shortcut == tool.DefaultShortcut)
			{
				continue;
			}

			overrides.Add(tool.Id, shortcut);
			affected.Add(tool.DefaultShortcut);
			affected.Add(shortcut);
		}

		affected.Remove(Keys.None);
		_overrides = overrides;
		// Keep empty groups so a tool's old shortcut stops selecting it after a rebind.
		_affectedKeys = affected.ToDictionary(key => key, key => _tools.Value
			.Where(tool => overrides.GetValueOrDefault(tool.Id, tool.DefaultShortcut) == key).ToArray());
		_lastKey = Keys.None;
	}

	public bool PreFilterMessage(ref Message message)
	{
		if (message.Msg is not (KeyDownMessage or SystemKeyDownMessage))
			return false;

		var keys = (Keys)message.WParam.ToInt32() | Control.ModifierKeys;
		var reverse = false;
		if (!_affectedKeys.TryGetValue(keys, out var candidates))
		{
			// Paint.NET cycles backwards when Shift is held on a shared letter key.
			var keyCode = keys & Keys.KeyCode;
			if ((keys & Keys.Modifiers) != Keys.Shift || !IsLetterOrDigit(keyCode) ||
			    !_affectedKeys.TryGetValue(keyCode, out candidates))
			{
				return false;
			}

			keys = keyCode;
			reverse = true;
		}

		if (!IsToolInput(Control.FromChildHandle(message.HWnd)) || PdnInternal.IsMenuActive ||
		    PdnInternal.ActiveDocumentWorkspace is not { } document || PdnInternal.GetActiveTool(document) is not { } activeTool ||
		    PdnInternal.ToolCapturesKeys(activeTool) || PdnInternal.IsToolPointerPressed(activeTool))
		{
			return false;
		}

		var now = Environment.TickCount64;
		var activeType = activeTool.GetType();
		var ordered = reverse ? candidates.Reverse() : candidates;
		var next = ordered.FirstOrDefault(tool => tool.ToolType != activeType || !tool.SkipIfActive);
		if (keys == _lastKey && now - _lastSwitch < CycleTimeoutMilliseconds &&
		    Array.Exists(candidates, tool => tool.ToolType == activeType))
		{
			next = ordered.SkipWhile(tool => tool.ToolType != activeType).Skip(1).FirstOrDefault() ?? next;
		}

		if (next != null)
			PdnInternal.SelectTool(document, next.ToolType);

		_lastKey = keys;
		_lastSwitch = now;
		return true;
	}

	private static bool IsToolInput(Control? control)
	{
		for (; control != null; control = control.Parent)
		{
			if (control is TextBoxBase or ComboBox or UpDownBase)
				return false;

			if (control is Form form)
				return form == PdnInternal.MainForm || (form.Owner == PdnInternal.MainForm && PdnInternal.IsFloatingToolForm(form));
		}

		return false;
	}
}
