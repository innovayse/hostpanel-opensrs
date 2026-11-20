using System.Reflection;
using System.Reflection.Emit;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Architecture;

/// <summary>
/// Pins the layer rules of the plugin: Domain depends on nothing of ours, Application depends on Domain and its own
/// ports, and only Infrastructure knows the outside world. The one exception is the entry point, which composes the
/// layers. The check reads the signatures and local variables of every member through reflection, private ones
/// included, and the types that the instructions of every body name: a call, a field access or a new object.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>The root namespace of the plugin.</summary>
    private const string Root = "Innovayse.Hostpanel.Plugins.OpenSrs";

    /// <summary>The members the reflection walk looks at: everything declared on the type itself.</summary>
    private const BindingFlags AllMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    /// <summary>The first byte of the two byte instructions.</summary>
    private const byte TwoByteOpCodePrefix = 0xFE;

    /// <summary>The plugin assembly.</summary>
    private static readonly Assembly PluginAssembly = typeof(OpenSrsRegistrarPlugin).Assembly;

    /// <summary>The instructions of the runtime by their value, to read the body of a member.</summary>
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    /// <summary>Domain rules and value types never reach the other layers.</summary>
    [Fact]
    public void Domain_AllTypes_DoNotReferenceApplicationOrInfrastructure()
    {
        var offences = Offences(TypesIn("Domain"), Root + ".Application", Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Domain stays free of the network (HTTP and its status codes alike), XML, configuration and logging.
    /// </summary>
    [Fact]
    public void Domain_AllTypes_DoNotReferenceTheNetworkXmlConfigurationOrLogging()
    {
        var offences = Offences(
            TypesIn("Domain"),
            "System.Net",
            "System.Xml",
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.Logging");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Application talks to the outside only through its ports; the entry point alone composes Infrastructure.
    /// </summary>
    [Fact]
    public void Application_AllTypesButTheEntryPoint_DoNotReferenceInfrastructure()
    {
        var types = TypesIn("Application").Where(t => Outermost(t) != typeof(OpenSrsRegistrarPlugin));

        var offences = Offences(types, Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>Infrastructure implements the ports of Application and never reaches back to the entry point.</summary>
    [Fact]
    public void Infrastructure_AllTypes_DoNotReferenceTheEntryPoint()
    {
        var offences = Offences(TypesIn("Infrastructure"), typeof(OpenSrsRegistrarPlugin).FullName!);

        Assert.Empty(offences);
    }

    /// <summary>
    /// The words of the OpenSRS wire (command and item names, the value tree, the readers of answers and the XML rules)
    /// live in Application, under <c>Protocol</c>, and never in Domain, which keeps only the pure rules of a registrar.
    /// </summary>
    [Fact]
    public void WireVocabulary_Types_LiveInTheProtocolFolderOfApplication()
    {
        var protocol = new[]
        {
            typeof(OpenSrsWireNames),
            typeof(OpenSrsKeys),
            typeof(OpenSrsCommands),
            typeof(OpenSrsAssoc),
            typeof(OpenSrsCharacters),
        };

        Assert.All(protocol, type => Assert.Equal(Root + ".Application.Protocol", type.Namespace));
        Assert.DoesNotContain(
            TypesIn("Domain"),
            type => protocol.Select(wire => wire.Name).Contains(type.Name, StringComparer.Ordinal));
    }

    /// <summary>Every layer holds types, so the checks above cannot pass by looking at nothing.</summary>
    /// <param name="layer">The layer folder.</param>
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void EveryLayer_Scanned_HoldsTypes(string layer)
    {
        Assert.NotEmpty(TypesIn(layer));
    }

    /// <summary>
    /// No type of the plugin sits outside the three layer folders (types the compiler embeds are not the plugin's).
    /// </summary>
    [Fact]
    public void EveryType_OfTheAssembly_LivesInALayer()
    {
        var stray = PluginAssembly.GetTypes()
            .Where(t => IsUnder(t.Namespace, Root))
            .Where(t => !IsInLayer(t, "Domain") && !IsInLayer(t, "Application") && !IsInLayer(t, "Infrastructure"))
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(stray);
    }

    /// <summary>
    /// A member that calls into a forbidden layer without a signature, a field or a local that names it is found: the
    /// scan reads the instructions of the body too.
    /// </summary>
    [Fact]
    public void Offences_CallWithoutAnyLocalOrSignature_IsFoundThroughTheInstructions()
    {
        var offences = Offences([typeof(InfrastructureCaller)], Root + ".Infrastructure");

        var expected = $"{typeof(InfrastructureCaller).FullName} references {typeof(OpenSrsSignature).FullName}";
        Assert.Equal(new[] { expected }, offences);
    }

    /// <summary>Lists the types of one layer, nested and compiler generated ones included.</summary>
    /// <param name="layer">The layer folder.</param>
    /// <returns>The types.</returns>
    private static List<Type> TypesIn(string layer)
    {
        return PluginAssembly.GetTypes().Where(t => IsInLayer(t, layer)).ToList();
    }

    /// <summary>Tells whether a type belongs to a layer by its namespace.</summary>
    /// <param name="type">The type.</param>
    /// <param name="layer">The layer folder.</param>
    /// <returns><see langword="true"/> when the namespace is the layer's or below it.</returns>
    private static bool IsInLayer(Type type, string layer)
    {
        return IsUnder(type.Namespace, Root + "." + layer);
    }

    /// <summary>Tells whether a namespace is the prefix itself or lies below it.</summary>
    /// <param name="ns">The namespace, possibly <see langword="null"/>.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns><see langword="true"/> for the prefix itself or anything below it.</returns>
    private static bool IsUnder(string? ns, string prefix)
    {
        return ns is not null && (ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal));
    }

    /// <summary>Finds the type a nested type was declared in, however deep.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The outermost declaring type, or the type itself.</returns>
    private static Type Outermost(Type type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>Finds every reference from the given types to a forbidden namespace or type.</summary>
    /// <param name="types">The types to inspect.</param>
    /// <param name="forbidden">The forbidden namespace or full type name prefixes.</param>
    /// <returns>One line per offence, naming the type and what it references.</returns>
    private static List<string> Offences(IEnumerable<Type> types, params string[] forbidden)
    {
        var offences = new List<string>();
        foreach (var type in types)
        {
            foreach (var referenced in ReferencedTypes(type))
            {
                var name = referenced.FullName ?? referenced.Namespace;
                if (name is not null && forbidden.Any(f => IsUnder(name, f)))
                {
                    offences.Add($"{type.FullName} references {name}");
                }
            }
        }

        return offences.Distinct().ToList();
    }

    /// <summary>
    /// Collects the types a type mentions: base type, interfaces, fields, properties, method and constructor
    /// signatures, locals, and the types the instructions of every body name.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The mentioned types, generic arguments and element types unwrapped.</returns>
    private static IEnumerable<Type> ReferencedTypes(Type type)
    {
        var found = new List<Type>();
        if (type.BaseType is not null)
        {
            found.Add(type.BaseType);
        }

        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(AllMembers).Select(f => f.FieldType));
        found.AddRange(type.GetProperties(AllMembers).Select(p => p.PropertyType));
        foreach (var method in type.GetMethods(AllMembers))
        {
            found.Add(method.ReturnType);
            found.AddRange(method.GetParameters().Select(p => p.ParameterType));
            found.AddRange(BodyTypesOf(method));
        }

        foreach (var constructor in type.GetConstructors(AllMembers))
        {
            found.AddRange(constructor.GetParameters().Select(p => p.ParameterType));
            found.AddRange(BodyTypesOf(constructor));
        }

        return found.SelectMany(Unwrap);
    }

    /// <summary>Reads the types a body mentions: its locals and the types its instructions name.</summary>
    /// <param name="member">The method or constructor.</param>
    /// <returns>The types; empty for a member without a body.</returns>
    private static IEnumerable<Type> BodyTypesOf(MethodBase member)
    {
        var body = member.GetMethodBody();
        if (body is null)
        {
            return [];
        }

        var locals = body.LocalVariables.Select(l => l.LocalType);
        return locals.Concat(InstructionTypesOf(member, body.GetILAsByteArray()!));
    }

    /// <summary>
    /// Reads the instructions of a body and collects the types behind the tokens they name: the declaring type, the
    /// result and the parameters of a called method or constructor, the type of a field, and a type itself.
    /// </summary>
    /// <param name="member">The method or constructor the body belongs to.</param>
    /// <param name="il">The instructions of the body.</param>
    /// <returns>The types the tokens name.</returns>
    private static List<Type> InstructionTypesOf(MethodBase member, byte[] il)
    {
        var found = new List<Type>();
        var typeArguments = member.DeclaringType is { IsGenericType: true } declaring
            ? declaring.GetGenericArguments()
            : null;
        var methodArguments = member.IsGenericMethod ? member.GetGenericArguments() : null;
        var position = 0;
        while (position < il.Length)
        {
            var code = OpCodesByValue[ReadOpCodeValue(il, ref position)];
            switch (code.OperandType)
            {
                case OperandType.InlineMethod:
                case OperandType.InlineField:
                case OperandType.InlineType:
                case OperandType.InlineTok:
                    var token = BitConverter.ToInt32(il, position);
                    found.AddRange(TypesOf(member.Module.ResolveMember(token, typeArguments, methodArguments)));
                    position += sizeof(int);
                    break;
                case OperandType.InlineSwitch:
                    position += sizeof(int) + (BitConverter.ToInt32(il, position) * sizeof(int));
                    break;
                default:
                    position += OperandSize(code.OperandType);
                    break;
            }
        }

        return found;
    }

    /// <summary>Reads the value of the instruction at a position, and moves the position past it.</summary>
    /// <param name="il">The instructions of the body.</param>
    /// <param name="position">Where the instruction starts; on return, where its operand starts.</param>
    /// <returns>The value of the instruction, as <see cref="OpCode.Value"/> holds it.</returns>
    private static short ReadOpCodeValue(byte[] il, ref int position)
    {
        var first = il[position++];
        return first == TwoByteOpCodePrefix
            ? (short)((TwoByteOpCodePrefix << 8) | il[position++])
            : first;
    }

    /// <summary>Gives the size of an operand that is neither a token nor a switch table.</summary>
    /// <param name="operandType">The kind of operand.</param>
    /// <returns>The size in bytes.</returns>
    private static int OperandSize(OperandType operandType)
    {
        return operandType switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => sizeof(byte),
            OperandType.InlineVar => sizeof(short),
            OperandType.InlineI8 or OperandType.InlineR => sizeof(long),
            _ => sizeof(int),
        };
    }

    /// <summary>Lists the types a member, a field or a type named by a token stands for.</summary>
    /// <param name="resolved">
    /// What the token resolved to, or <see langword="null"/> when it resolved to nothing.
    /// </param>
    /// <returns>The types the thing is made of.</returns>
    private static IEnumerable<Type> TypesOf(MemberInfo? resolved)
    {
        switch (resolved)
        {
            case Type type:
                return [type];
            case FieldInfo field:
                return [field.DeclaringType!, field.FieldType];
            case ConstructorInfo constructor:
                return constructor.GetParameters().Select(p => p.ParameterType).Append(constructor.DeclaringType!);
            case MethodInfo method:
                return method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType)
                    .Append(method.DeclaringType!);
            default:
                return [];
        }
    }

    /// <summary>Unwraps arrays, references and generic arguments down to the types they mention.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The type and everything it is built from.</returns>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;
        if (type.HasElementType && type.GetElementType() is { } element)
        {
            foreach (var inner in Unwrap(element))
            {
                yield return inner;
            }
        }

        if (type.IsConstructedGenericType)
        {
            foreach (var argument in type.GetGenericArguments().SelectMany(Unwrap))
            {
                yield return argument;
            }
        }
    }
}
