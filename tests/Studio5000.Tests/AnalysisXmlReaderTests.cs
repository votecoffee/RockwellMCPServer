using System.Text;
using System.Xml;
using System.Xml.Linq;
using Studio5000.Core;
using Xunit;

namespace Studio5000.Tests;

public sealed class AnalysisXmlReaderTests
{
    [Fact]
    public void Analysis_load_preserves_the_regular_tree()
    {
        const string saved = """
            <?xml version="1.0" encoding="utf-16"?>
            <!-- export -->
            <RSLogix5000Content xmlns:extra="urn:example">
              <Controller Name="Demo" extra:source="file">
                <Programs><Program Name="Main"><Routines><Routine Name="Run" Type="RLL">
                  <RLLContent><Rung Number="0">
                    <?step saved?>
                    <Comment><![CDATA[Read & verify]]></Comment><Text>NOP();</Text>
                  </Rung></RLLContent>
                </Routine></Routines></Program></Programs>
              </Controller>
            </RSLogix5000Content>
            """;
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(saved)).ToArray();
        Assert.True(XNode.DeepEquals(XmlProjects.Parse(bytes), XmlProjects.ParseForAnalysis(bytes)));
    }

    [Fact]
    public void Checks_depth_and_element_budget_at_the_boundary()
    {
        static byte[] Document(string content) =>
            Encoding.UTF8.GetBytes("<RSLogix5000Content><Controller>" + content + "</Controller></RSLogix5000Content>");
        static string Nested(int depth) => string.Concat(Enumerable.Repeat("<N>", depth)) +
            string.Concat(Enumerable.Repeat("</N>", depth));
        Assert.NotNull(XmlProjects.ParseForAnalysis(Document(Nested(63))).Root);
        Assert.Equal("comparison_limit",
            Assert.Throws<OperationException>(() => XmlProjects.ParseForAnalysis(Document(Nested(64)))).Code);
        var over = string.Concat(Enumerable.Repeat("<N/>", ProjectComparison.MaximumAnalysisElements - 1));
        Assert.Equal("comparison_limit",
            Assert.Throws<OperationException>(() => XmlProjects.ParseForAnalysis(Document(over))).Code);
    }

    [Theory]
    [InlineData("<!DOCTYPE RSLogix5000Content [<!ENTITY a 'doctype'>]><RSLogix5000Content><Controller/></RSLogix5000Content>")]
    [InlineData("<RSLogix5000Content><Controller/></RSLogix5000Content><extra/>")]
    public void Rejects_disallowed_markup_and_trailing_content(string xml)
    {
        Assert.Throws<XmlException>(() => XmlProjects.ParseForAnalysis(Encoding.UTF8.GetBytes(xml)));
    }
}
