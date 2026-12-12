using System.Windows.Forms;

namespace PdnKeyMapper;

internal sealed class KeybindAction(string name, string? id, IReadOnlyList<KeybindAction> children)
{
	public string Name { get; } = name;
	public string? Id { get; } = id;
	public IReadOnlyList<KeybindAction> Children { get; } = children;
	public Keys Shortcut { get; set; }
}
