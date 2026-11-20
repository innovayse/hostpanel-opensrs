using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Infrastructure;

/// <summary>Reading the documents OpenSRS answers with, and refusing everything that is not one.</summary>
public sealed class OpenSrsXmlReaderTests
{
    /// <summary>The items of a successful answer.</summary>
    private const string Success = "<item key=\"is_success\">1</item><item key=\"response_code\">200</item>";

    /// <summary>The envelope of a minimal answer, to which a test adds items.</summary>
    /// <param name="items">The items of the top level associative array.</param>
    /// <returns>The document body, without a prolog.</returns>
    private static string Envelope(string items)
    {
        return "<OPS_envelope><header><version>0.9</version></header><body><data_block><dt_assoc>" + items
            + "</dt_assoc></data_block></body></OPS_envelope>";
    }

    /// <summary>
    /// An answer with each of the three forms of the OpenSRS document type declaration, or none, is read.
    /// </summary>
    /// <param name="prolog">The text in front of the envelope.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<?xml version='1.0' encoding='UTF-8' standalone='no' ?>")]
    [InlineData("<?xml version='1.0' encoding='UTF-8' standalone='no' ?><!DOCTYPE OPS_envelope SYSTEM 'ops.dtd'>")]
    [InlineData("<?xml version=\"1.0\"?>\n<!DOCTYPE OPS_envelope SYSTEM \"ops.dtd\">\n")]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE OPS_envelope>")]
    public void Read_KnownPrologs_AreAccepted(string prolog)
    {
        var reply = OpenSrsXmlReader.Read(prolog + Envelope(Success));

        Assert.True(reply.IsSuccess);
        Assert.Equal(200, reply.ResponseCode);
        Assert.Empty(reply.Attributes.Items);
    }

    /// <summary>
    /// A document type declaration that is not exactly the one OpenSRS writes is left to the parser, which refuses it.
    /// </summary>
    /// <param name="prolog">The text in front of the envelope.</param>
    [Theory]
    [InlineData("<!DOCTYPE OPS_envelope SYSTEM 'other.dtd'>")]
    [InlineData("<!DOCTYPE OPS_envelope SYSTEM'ops.dtd'>")]
    [InlineData("<!DOCTYPE OPS_envelope SYSTEM 'ops.dtd\"'>")]
    [InlineData("<!DOCTYPE OPS_envelopeX>")]
    [InlineData("<!DOCTYPE OPS_envelope PUBLIC 'ops.dtd'>")]
    [InlineData("<!DOCTYPE other>")]
    [InlineData("<?xml version='1.0'<!DOCTYPE OPS_envelope>")]
    public void Read_UnknownDoctype_IsMalformed(string prolog)
    {
        var failure = Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(prolog + Envelope(Success)));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
    }

    /// <summary>
    /// A document type declaration with definitions is refused, and nothing in it is expanded or loaded.
    /// </summary>
    [Fact]
    public void Read_DoctypeWithAnEntity_IsMalformed()
    {
        const string hostile = "<?xml version='1.0'?><!DOCTYPE OPS_envelope [<!ENTITY secret \"EXPANDED\">]>";
        var text = hostile
            + Envelope(
                "<item key=\"is_success\">1</item><item key=\"response_code\">200</item><item "
                    + "key=\"x\">&secret;</item>");

        var failure = Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(text));

        Assert.Equal(OpenSrsApiFailure.Malformed, failure.Failure);
        Assert.DoesNotContain("EXPANDED", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A document type that points at another document is refused.</summary>
    [Fact]
    public void Read_DoctypeWithAnExternalSystem_IsMalformed()
    {
        var text = "<?xml version='1.0'?><!DOCTYPE OPS_envelope SYSTEM 'http://attacker.example.test/x.dtd'>"
            + Envelope(Success);

        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(text)).Failure);
    }

    /// <summary>Nested values, scalars and arrays are read into the tree.</summary>
    [Fact]
    public void Read_NestedValues_AreRead()
    {
        var items = Success
            + "<item key=\"attributes\"><dt_assoc><item key=\"a\">x</item><item key=\"list\"><dt_array><item "
            + "key=\"0\">p</item><item key=\"1\"><dt_assoc><item key=\"k\">v</item></dt_assoc></item></dt_array>"
            + "</item><item key=\"empty\"></item></dt_assoc></item>";

        var reply = OpenSrsXmlReader.Read(Envelope(items));

        Assert.Equal("x", reply.Attributes.Text("a"));
        Assert.Equal("", reply.Attributes.Text("empty"));
        var list = reply.Attributes.List("list")!;
        Assert.Equal("p", Assert.IsType<OpenSrsScalar>(list.Items[0]).Text);
        Assert.Equal("v", Assert.IsType<OpenSrsAssoc>(list.Items[1]).Text("k"));
    }

    /// <summary>An empty attributes item is no attributes.</summary>
    [Fact]
    public void Read_EmptyAttributesItem_IsEmpty()
    {
        var reply = OpenSrsXmlReader.Read(Envelope(Success + "<item key=\"attributes\"></item>"));

        Assert.Empty(reply.Attributes.Items);
    }

    /// <summary>Everything that is not a well formed answer of the protocol is malformed.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("not xml")]
    [InlineData("<OPS_envelope><header>")]
    [InlineData("<html><body>Bad gateway</body></html>")]
    [InlineData("<OPS_envelope><header/><body/></OPS_envelope>")]
    [InlineData(
        "<OPS_envelope><header/><body><data_block><dt_assoc><item key=\"response_code\">200</item></dt_assoc>"
            + "</data_block></body></OPS_envelope>")]
    [InlineData(
        "<OPS_envelope><header/><body><data_block><dt_assoc><item key=\"is_success\">maybe</item><item "
            + "key=\"response_code\">200</item></dt_assoc></data_block></body></OPS_envelope>")]
    [InlineData(
        "<OPS_envelope><header/><body><data_block><dt_assoc><item key=\"is_success\">1</item><item "
            + "key=\"response_code\">two hundred</item></dt_assoc></data_block></body></OPS_envelope>")]
    [InlineData(
        "<OPS_envelope><header/><body><data_block><dt_scalar>text</dt_scalar></data_block></body></OPS_envelope>")]
    public void Read_NotAnAnswer_IsMalformed(string text)
    {
        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(text)).Failure);
    }

    /// <summary>An item name that repeats, an item without a name and attributes that are text are malformed.</summary>
    /// <param name="items">The items of the top level associative array.</param>
    [Theory]
    [InlineData(
        "<item key=\"is_success\">1</item><item key=\"is_success\">1</item><item key=\"response_code\">200</item>")]
    [InlineData("<item key=\"is_success\">1</item><item key=\"response_code\">200</item><item>no name</item>")]
    [InlineData(
        "<item key=\"is_success\">1</item><item key=\"response_code\">200</item><item key=\"attributes\">text</item>")]
    [InlineData("<item key=\"is_success\">1</item><item key=\"response_code\">200</item><other/>")]
    public void Read_BrokenItems_AreMalformed(string items)
    {
        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(Envelope(items))).Failure);
    }

    /// <summary>Values nested deeper than the limit are malformed.</summary>
    [Fact]
    public void Read_TooDeep_IsMalformed()
    {
        var deep = string.Concat(Enumerable.Repeat("<item key=\"n\"><dt_assoc>", OpenSrsLimits.MaxValueDepth + 2))
            + string.Concat(Enumerable.Repeat("</dt_assoc></item>", OpenSrsLimits.MaxValueDepth + 2));

        Assert.Equal(
            OpenSrsApiFailure.Malformed,
            Assert.Throws<OpenSrsApiException>(() => OpenSrsXmlReader.Read(Envelope(Success + deep))).Failure);
    }
}
