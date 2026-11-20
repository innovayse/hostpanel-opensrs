using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Infrastructure;

/// <summary>Writing a command as the document of the protocol.</summary>
public sealed class OpenSrsXmlWriterTests
{
    /// <summary>
    /// The document starts with the declaration and the document type OpenSRS expects, and holds the envelope.
    /// </summary>
    [Fact]
    public void Write_Command_StartsWithTheDeclarationAndTheDocumentType()
    {
        var xml = OpenSrsXmlWriter.Write(new OpenSrsCommand(OpenSrsAction.GetBalance, OpenSrsObject.Domain, null));

        Assert.StartsWith(
            "<?xml version='1.0' encoding='UTF-8' standalone='no' ?><!DOCTYPE OPS_envelope SYSTEM \"ops.dtd\">"
                + "<OPS_envelope>",
            xml,
            StringComparison.Ordinal);
        Assert.Contains("<version>0.9</version>", xml, StringComparison.Ordinal);
        Assert.Contains("<item key=\"action\">GET_BALANCE</item>", xml, StringComparison.Ordinal);
        Assert.Contains("<item key=\"object\">DOMAIN</item>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("attributes", xml, StringComparison.Ordinal);
    }

    /// <summary>The document has no indentation, so the signature covers exactly what is sent.</summary>
    [Fact]
    public void Write_Command_HasNoLineBreaks()
    {
        var xml = OpenSrsXmlWriter.Write(
            new OpenSrsCommand(
                OpenSrsAction.Lookup,
                OpenSrsObject.Domain,
                OpenSrsAssoc.Empty.With("domain", "example.com")));

        Assert.DoesNotContain('\n', xml);
    }

    /// <summary>Text with markup characters is escaped and reads back unchanged.</summary>
    [Fact]
    public void Write_MarkupInAValue_IsEscapedAndRoundTrips()
    {
        const string hostile = "</item><item key=\"x\">&amp;'\"<";
        var xml = OpenSrsXmlWriter.Write(
            new OpenSrsCommand(
                OpenSrsAction.Modify,
                OpenSrsObject.Domain,
                OpenSrsAssoc.Empty.With("org_name", hostile)));

        var top = (OpenSrsAssoc)FakeXml.Read(
            XDocument.Parse(xml).Root!.Element("body")!.Element("data_block")!.Elements().Single());

        Assert.Equal(hostile, top.Assoc("attributes")!.Text("org_name"));
    }

    /// <summary>A key and a value in an array are written by position.</summary>
    [Fact]
    public void Write_List_IsWrittenByPosition()
    {
        var attributes = OpenSrsAssoc.Empty.With(
            "assign_ns",
            new OpenSrsList([new OpenSrsScalar("a.example"), new OpenSrsScalar("b.example")]));

        var xml = OpenSrsXmlWriter.Write(
            new OpenSrsCommand(OpenSrsAction.AdvancedUpdateNameservers, OpenSrsObject.Domain, attributes));

        Assert.Contains(
            "<dt_array><item key=\"0\">a.example</item><item key=\"1\">b.example</item></dt_array>",
            xml,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// A value that is none of the three kinds of the protocol is a fault of the plugin, not bad input.
    /// </summary>
    [Fact]
    public void Write_UnknownKindOfValue_ThrowsInvalidOperation()
    {
        var attributes = OpenSrsAssoc.Empty.With("odd", new UnknownValue());

        Assert.Throws<InvalidOperationException>(
            () => OpenSrsXmlWriter.Write(new OpenSrsCommand(OpenSrsAction.Modify, OpenSrsObject.Domain, attributes)));
    }

    /// <summary>
    /// A character that XML cannot carry stops the command before it is sent, and the exception holds none of the data.
    /// </summary>
    [Fact]
    public void Write_ControlCharacter_ThrowsWithoutTheData()
    {
        var attributes = OpenSrsAssoc.Empty.With("first_name", "SECRET\u0001NAME");

        var failure = Assert.Throws<OpenSrsApiException>(
            () => OpenSrsXmlWriter.Write(new OpenSrsCommand(OpenSrsAction.Modify, OpenSrsObject.Domain, attributes)));

        Assert.Equal(OpenSrsApiFailure.InvalidRequest, failure.Failure);
        Assert.DoesNotContain("SECRET", failure.Message, StringComparison.Ordinal);
    }
}
