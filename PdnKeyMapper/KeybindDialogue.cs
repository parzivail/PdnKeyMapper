using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using BrightIdeasSoftware;
using PaintDotNet.Effects;

namespace PdnKeyMapper;

public class KeybindDialogue : EffectConfigForm2
{
	public class ConfigToken : EffectConfigToken
	{
		public override object Clone() => (object) new ConfigToken();
	}
	
	private readonly TreeListView _keybindTree;

	public KeybindDialogue()
	{
		SuspendLayout();

		Size = new Size(700, 500);
		Icon = PdnInternal.MainForm.Icon;
		ShowIcon = true;

		_keybindTree = new TreeListView()
		{
			Dock = DockStyle.Fill,
			BorderStyle = BorderStyle.None,
		};
		Controls.Add(_keybindTree);

		_keybindTree.CanExpandGetter = row => ((KeybindAction)row).Children.Count > 0;
		_keybindTree.ChildrenGetter = row => ((KeybindAction)row).Children;
		_keybindTree.FullRowSelect = true;
		_keybindTree.CellEditActivation = ObjectListView.CellEditActivateMode.DoubleClick;
		_keybindTree.CellEditStarting += KeybindTreeOnCellEditStarting;

		_keybindTree.AllColumns.Add(new OLVColumn("Name", nameof(KeybindAction.Name)) { Width = 450, IsEditable = false });
		_keybindTree.AllColumns.Add(new OLVColumn("Shortcut", nameof(KeybindAction.Shortcut))
		{
			FillsFreeSpace = true,
			AspectGetter = row => row is KeybindAction { Id: not null } action
				? KeybindManager.StringifyKeys(action.Shortcut)
				: "",
			AspectPutter = SetShortcut
		});
		_keybindTree.RebuildColumns();

		foreach (var menu in PdnInternal.MainMenu.Items.OfType<ToolStripMenuItem>().Where(PdnInternal.IsEffectMenu))
			PdnInternal.EnsureEffectMenuPopulated(menu);

		var rows = GetRows(PdnInternal.MainMenu.Items);
		rows.Add(KeybindManager.Tools.GetToolsRow());
		_keybindTree.SetObjects(rows);
		_keybindTree.ExpandAll();
		
		ResumeLayout(true);
	}

	private static void SetShortcut(object row, object value)
	{
		if (row is not KeybindAction { Id: { } id } action)
			return;

		var keys = Keys.None;
		if (value is string text && !string.IsNullOrWhiteSpace(text) && !KeybindManager.TryParseKeys(text, out keys))
			return;

		if (ToolKeybinds.IsToolId(id) ? !ToolKeybinds.IsValidShortcut(keys) : keys != Keys.None && !ToolStripManager.IsValidShortcut(keys))
			return;

		KeybindManager.SaveShortcut(id, keys);
		action.Shortcut = keys;
	}

	private static void KeybindTreeOnCellEditStarting(object sender, CellEditEventArgs e)
	{
		if (e.RowObject is not KeybindAction { Id: not null })
			e.Cancel = true;
	}

	private static List<KeybindAction> GetRows(ToolStripItemCollection items, string? parentId = null)
	{
		var rows = new List<KeybindAction>();
		foreach (var item in items.OfType<ToolStripMenuItem>())
		{
			var id = KeybindManager.GetItemId(item, parentId);
			var name = GetDisplayName(item, id);
			if (string.IsNullOrWhiteSpace(name))
				continue;

			var children = GetRows(item.DropDownItems, id);
			var isAction = parentId != null && !item.HasDropDownItems && !string.IsNullOrEmpty(item.Name);
			rows.Add(new KeybindAction(name, isAction ? id : null, children) { Shortcut = item.ShortcutKeys });
		}

		return rows;
	}

	private static string GetDisplayName(ToolStripMenuItem item, string id)
	{
		var text = item.Text;
		if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrEmpty(item.Name))
		{
			// Some regular commands load their localized text only when opened.
			var resourceKey = id + ".Text";
			text = PdnInternal.PdnResourcesGetString(resourceKey);
			if (text == resourceKey)
				return "";
		}

		// Strip mnemonic markers while preserving an escaped literal ampersand.
		return Regex.Replace(text ?? "", "&(.)", "$1");
	}

	protected override EffectConfigToken OnCreateInitialToken()
	{
		return new ConfigToken();
	}

	protected override void OnUpdateDialogFromToken(EffectConfigToken token)
	{
	}

	protected override void OnUpdateTokenFromDialog(EffectConfigToken dstToken)
	{
	}
}
