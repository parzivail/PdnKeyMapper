using System.Reflection;
using System.Windows.Forms;

namespace PdnKeyMapper;

public class PdnInternal
{
	private static readonly Lazy<Assembly> _pdnAssembly = new(() => AppDomain.CurrentDomain.GetAssemblies().First(assembly => assembly.ManifestModule.Name == "paintdotnet.dll"));
	private static readonly Lazy<Assembly> _pdnResourcesAssembly = new(() => AppDomain.CurrentDomain.GetAssemblies().First(assembly => assembly.ManifestModule.Name == "PaintDotNet.Resources.dll"));

	private static readonly Lazy<Type> _pdnResourcesType = new(() => PdnResourcesAssembly.GetType("PaintDotNet.Resources.PdnResources"));
	private static readonly Lazy<MethodInfo> _pdnResourcesGetString = new(() => PdnResourcesType.GetMethod("GetString", new[] { typeof(string) }));

	private static readonly Lazy<Type> _programType = new(() => PdnAssembly.GetType("PaintDotNet.Program"));
	private static readonly Lazy<object> _programInstance = new(() => ProgramType.GetPrivateField(null, "instance"));

	private static readonly Lazy<Type> _formType = new(() => PdnAssembly.GetType("PaintDotNet.Dialogs.MainForm"));
	private static readonly Lazy<Form> _formInstance = new(() => (Form)ProgramType.GetPrivateField(Program, "mainForm"));

	private static readonly Lazy<Type> _appWorkspaceType = new(() => PdnAssembly.GetType("PaintDotNet.Controls.AppWorkspace"));
	private static readonly Lazy<Control> _appWorkspaceInstance = new(() => (Control)MainFormType.GetPrivateField(MainForm, "appWorkspace"));

	private static readonly Lazy<Type> _pdnToolBarType = new(() => PdnAssembly.GetType("PaintDotNet.Controls.PdnToolBar"));
	private static readonly Lazy<Control> _pdnToolBar = new(() => AppWorkspaceType.GetPrivateField<Control>(AppWorkspace, "toolBar"));

	private static readonly Lazy<Type> _pdnMenuItemType = new(() => PdnAssembly.GetType("PaintDotNet.Menus.PdnMenuItem"));
	private static readonly Lazy<PropertyInfo> _pdnMenuItemShortcutKeys = new(() => PdnMenuItemType.GetProperty("ShortcutKeys", BindingFlags.Public | BindingFlags.Instance));
	private static readonly Lazy<Type> _effectMenuType = new(() => PdnAssembly.GetType("PaintDotNet.Menus.EffectMenuBase", throwOnError: true)!);
	private static readonly Lazy<FieldInfo> _effectMenuPopulated = new(() => _effectMenuType.Value.GetField("menuPopulated", BindingFlags.Instance | BindingFlags.NonPublic)!);
	private static readonly Lazy<MethodInfo> _populateEffectMenu = new(() => _effectMenuType.Value.GetMethod("PopulateMenu", BindingFlags.Instance | BindingFlags.NonPublic)!);

	private static readonly Lazy<ToolStrip> _pdnMainMenu = new(() => PdnToolBarType.GetPrivateField<ToolStrip>(PdnInternal.ToolBar, "mainMenu"));

	private static readonly Lazy<PropertyInfo> _activeDocument = new(() => AppWorkspaceType.GetProperty("ActiveDocumentWorkspace")!);
	private static readonly Lazy<PropertyInfo> _activeTool = new(() => _activeDocument.Value.PropertyType.GetProperty("Tool")!);
	private static readonly Lazy<MethodInfo> _setTool = new(() => _activeDocument.Value.PropertyType.GetMethod("SetTool", [typeof(Type)])!);
	private static readonly Lazy<MethodInfo> _toolCapturesKeys = new(() => _activeTool.Value.PropertyType.GetMethod("IsCapturingKeys")!);
	private static readonly Lazy<PropertyInfo> _toolPointerPressed = new(() => _activeTool.Value.PropertyType.GetProperty("IsPointerPressed")!);
	private static readonly Lazy<Type> _floatingToolForm = new(() => PdnAssembly.GetType("PaintDotNet.Dialogs.FloatingToolForm", throwOnError: true)!);
	private static readonly Lazy<PropertyInfo> _menuActive = new(() => typeof(PaintDotNet.PdnBaseForm).Assembly
		.GetType("PaintDotNet.Controls.MenuStripEx", throwOnError: true)!
		.GetProperty("IsAnyMenuOrDropDownActive", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!);

	public static Assembly PdnAssembly => _pdnAssembly.Value;
	public static Assembly PdnResourcesAssembly => _pdnResourcesAssembly.Value;

	public static Type PdnResourcesType => _pdnResourcesType.Value;
	public static string PdnResourcesGetString(string value) => (string)_pdnResourcesGetString.Value.Invoke(null, new object[] { value });

	public static Type ProgramType => _programType.Value;
	public static object Program => _programInstance.Value;

	public static Type MainFormType => _formType.Value;
	public static Form MainForm => _formInstance.Value;

	public static Type PdnMenuItemType => _pdnMenuItemType.Value;
	public static void PdnMenuItemShortcutKeysSet(ToolStripMenuItem source, Keys value) => _pdnMenuItemShortcutKeys.Value.SetValue(source, value);

	internal static bool IsEffectMenu(ToolStripMenuItem item) => _effectMenuType.Value.IsInstanceOfType(item);

	internal static void EnsureEffectMenuPopulated(ToolStripMenuItem item)
	{
		// Populate without opening the drop-down or resetting its repeat-effect item.
		if (_effectMenuPopulated.Value.GetValue(item) is false)
			_populateEffectMenu.Value.Invoke(item, null);
	}

	public static Type PdnToolBarType => _pdnToolBarType.Value;
	public static Control ToolBar => _pdnToolBar.Value;

	public static ToolStrip MainMenu => _pdnMainMenu.Value;

	public static Type AppWorkspaceType => _appWorkspaceType.Value;
	public static Control AppWorkspace => _appWorkspaceInstance.Value;

	public static Control? ActiveDocumentWorkspace => (Control?)_activeDocument.Value.GetValue(AppWorkspace);

	internal static bool IsMenuActive => (bool)_menuActive.Value.GetValue(null)!;
	internal static bool IsFloatingToolForm(Form form) => _floatingToolForm.Value.IsInstanceOfType(form);
	internal static object? GetActiveTool(Control document) => _activeTool.Value.GetValue(document);
	internal static bool ToolCapturesKeys(object tool) => (bool)_toolCapturesKeys.Value.Invoke(tool, null)!;
	internal static bool IsToolPointerPressed(object tool) => (bool)_toolPointerPressed.Value.GetValue(tool)!;

	internal static void SelectTool(Control document, Type toolType)
	{
		document.Focus();
		_setTool.Value.Invoke(document, [toolType]);
	}

	internal static ToolBinding[] GetTools()
	{
		var infosProperty = _activeDocument.Value.PropertyType.GetProperty("ToolInfos", BindingFlags.Static | BindingFlags.Public)!;
		var infoType = infosProperty.PropertyType.GetElementType()!;
		var displayName = infoType.GetProperty("DisplayName")!;
		var toolType = infoType.GetProperty("ToolType")!;
		var hotKey = infoType.GetProperty("HotKey")!;
		var skipIfActive = infoType.GetProperty("SkipIfActiveOnHotKey")!;

		return ((Array)infosProperty.GetValue(null)!).Cast<object>()
			.Select(info => new ToolBinding((Type)toolType.GetValue(info)!, (string)displayName.GetValue(info)!,
				(Keys)char.ToUpperInvariant((char)hotKey.GetValue(info)!), (bool)skipIfActive.GetValue(info)!))
			.ToArray();
	}
}
