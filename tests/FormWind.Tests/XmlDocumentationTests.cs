using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace FormWind.Tests;

/// <summary>The XML documentation next to FormWind.dll describes only members an application can use.</summary>
public class XmlDocumentationTests
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Assembly Library = typeof(TwTheme).Assembly;

    private static bool IsVisible(MethodBase? method) => method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);

    private static bool IsVisible(MemberInfo member) => member switch
    {
        Type type => IsVisible(type),
        MethodBase method => IsVisible(method),
        PropertyInfo property => IsVisible(property.GetMethod) || IsVisible(property.SetMethod),
        EventInfo item => IsVisible(item.AddMethod),
        FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
        _ => false,
    };

    private static bool IsVisible(Type type) =>
        type.IsPublic || (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamORAssem) && IsVisible(type.DeclaringType!);

    // Belgedeki ad (M:FormWind.TwGrid.SetTree``1(…)) için derlemede uygulamanın görebildiği bir üye var mı?
    private static bool IsPublicMember(string id)
    {
        var path = id.Substring(2).Split('(')[0];
        if (id[0] == 'T') return Library.GetTypes().Any(t => t.FullName!.Replace('+', '.') == path && IsVisible(t));
        int dot = path.LastIndexOf('.');
        var type = Library.GetTypes().FirstOrDefault(t => t.FullName!.Replace('+', '.') == path.Substring(0, dot));
        var name = Regex.Replace(path.Substring(dot + 1), "``\\d+$", "").Replace('#', '.');
        return type != null && IsVisible(type) && type.GetMember(name, All).Any(IsVisible);
    }

    private static string[] DocumentedMembers()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "FormWind.xml");
        return XDocument.Load(file).Descendants("member").Select(m => m.Attribute("name")!.Value).ToArray();
    }

    [Fact]
    public void Documented_members_are_public() =>
        Assert.Equal(Array.Empty<string>(), DocumentedMembers().Where(id => !IsPublicMember(id)));

    [Fact]
    public void Public_controls_keep_their_documentation()
    {
        var members = DocumentedMembers();
        foreach (var id in new[]
        {
            "T:FormWind.TwChip", "P:FormWind.TwChip.ClassHeight", "M:FormWind.TwTheme.SetColor(System.String,System.String,System.Drawing.Color)",
            "M:FormWind.TwTextBatch.#ctor(System.Drawing.Graphics)", "E:FormWind.TwChip.RemoveClick", "F:FormWind.TwTextParagraphKind.Heading",
        }) Assert.Contains(id, members);
        Assert.True(members.Length > 1300, "members: " + members.Length);
    }
}
