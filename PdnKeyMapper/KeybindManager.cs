using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;

namespace PdnKeyMapper;

public static class KeybindManager
{
	private static int _hookStarted;
	private static Dictionary<string, string> _shortcuts = new();
	internal static ToolKeybinds Tools { get; } = new();

	public static void HookForm()
	{
		var mainFormField = PdnInternal.ProgramType.GetField("mainForm", BindingFlags.Instance | BindingFlags.NonPublic);

		if (mainFormField == null || Interlocked.Exchange(ref _hookStarted, 1) != 0)
			return;

		new Thread(async () =>
		{
			await TaskWaiter.WaitUntil(() => mainFormField.GetValue(PdnInternal.Program) != null, 500);

			await TaskWaiter.WaitUntil(() => PdnInternal.ActiveDocumentWorkspace != null, 500);

			PdnInternal.MainForm.Invoke(Initialize);
		}).Start();
	}

	public static Dictionary<string, string> ReadConfig()
	{
		if (!File.Exists("keymap.json"))
			return new Dictionary<string, string>();
		return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText("keymap.json")) ?? new();
	}

	public static void WriteConfig(Dictionary<string, string> dict)
	{
		File.WriteAllText("keymap.json", JsonSerializer.Serialize(dict, new JsonSerializerOptions()
		{
			WriteIndented = true
		}));
	}

	private static void Initialize()
	{
		_shortcuts = ReadConfig();
		Tools.UpdateBindings(_shortcuts);
		Application.AddMessageFilter(Tools);

		foreach (var menu in PdnInternal.MainMenu.Items.OfType<ToolStripMenuItem>())
		{
			if (PdnInternal.IsEffectMenu(menu))
			{
				// Paint.NET rebuilds these menus after closing them. Restore shortcuts on the new items.
				menu.DropDown.ItemAdded += (_, e) =>
				{
					if (e.Item is ToolStripMenuItem item)
						ApplyShortcuts(item, menu.Name);
				};
				if (_shortcuts.Keys.Any(id => id.StartsWith(menu.Name + ".", StringComparison.Ordinal)))
					PdnInternal.EnsureEffectMenuPopulated(menu);
			}

			ApplyShortcuts(menu, null);
		}
	}

	internal static string GetItemId(ToolStripMenuItem item, string? parentId)
	{
		// Unnamed submenus still contribute an empty segment to existing shortcut IDs.
		return parentId == null ? item.Name ?? "" : parentId + "." + item.Name;
	}

	private static void ApplyShortcuts(ToolStripMenuItem item, string? parentId)
	{
		var id = GetItemId(item, parentId);
		if (!string.IsNullOrEmpty(item.Name) && _shortcuts.TryGetValue(id, out var value) &&
		    TryParseKeys(value, out var keys) && (keys == Keys.None || ToolStripManager.IsValidShortcut(keys)) &&
		    item.ShortcutKeys != keys)
		{
			PdnInternal.PdnMenuItemShortcutKeysSet(item, keys);
		}

		foreach (var child in item.DropDownItems.OfType<ToolStripMenuItem>())
			ApplyShortcuts(child, id);
	}

	internal static void SaveShortcut(string id, Keys keys)
	{
		var config = ReadConfig();
		config[id] = StringifyKeys(keys);
		WriteConfig(config);
		_shortcuts = config;

		if (ToolKeybinds.IsToolId(id))
		{
			Tools.UpdateBindings(config);
			return;
		}

		// The item displayed in the dialog may have been replaced since the dialog opened.
		foreach (var menu in PdnInternal.MainMenu.Items.OfType<ToolStripMenuItem>())
			ApplyShortcuts(menu, null);
	}

	public static string StringifyKeys(Keys keys)
	{
		return TypeDescriptor.GetConverter(typeof(Keys)).ConvertToString(keys);
	}

	public static bool TryParseKeys(string value, out Keys keys)
	{
		try
		{
			keys = (Keys)(TypeDescriptor.GetConverter(typeof(Keys)).ConvertFromString(value) ?? Keys.None);
			return true;
		}
		catch
		{
			keys = Keys.None;
			return false;
		}
	}
}
