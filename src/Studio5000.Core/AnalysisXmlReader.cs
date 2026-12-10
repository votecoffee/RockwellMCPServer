using System.Xml;

namespace Studio5000.Core;

// Apply the analysis bounds as LINQ to XML advances the configured source
// reader, before it materializes each new element.
internal sealed class AnalysisXmlReader(XmlReader source) : XmlReader
{
    private int elements;

    public override bool Read()
    {
        if (!source.Read()) return false;
        if (source.NodeType == XmlNodeType.Element &&
            (++elements > ProjectComparison.MaximumAnalysisElements || source.Depth > 64))
            throw new OperationException("comparison_limit",
                "Analysis supports 1000000 XML elements and 64 nesting levels per project.");
        return true;
    }

    public override XmlReaderSettings? Settings => source.Settings;
    public override int AttributeCount => source.AttributeCount;
    public override string BaseURI => source.BaseURI;
    public override int Depth => source.Depth;
    public override bool EOF => source.EOF;
    public override bool IsEmptyElement => source.IsEmptyElement;
    public override string LocalName => source.LocalName;
    public override string NamespaceURI => source.NamespaceURI;
    public override XmlNameTable NameTable => source.NameTable;
    public override XmlNodeType NodeType => source.NodeType;
    public override string Prefix => source.Prefix;
    public override ReadState ReadState => source.ReadState;
    public override string Value => source.Value;
    public override string GetAttribute(int i) => source.GetAttribute(i);
    public override string? GetAttribute(string name) => source.GetAttribute(name);
    public override string? GetAttribute(string name, string? namespaceUri) => source.GetAttribute(name, namespaceUri);
    public override string? LookupNamespace(string prefix) => source.LookupNamespace(prefix);
    public override bool MoveToAttribute(string name) => source.MoveToAttribute(name);
    public override bool MoveToAttribute(string name, string? ns) => source.MoveToAttribute(name, ns);
    public override void MoveToAttribute(int i) => source.MoveToAttribute(i);
    public override bool MoveToElement() => source.MoveToElement();
    public override bool MoveToFirstAttribute() => source.MoveToFirstAttribute();
    public override bool MoveToNextAttribute() => source.MoveToNextAttribute();
    public override bool ReadAttributeValue() => source.ReadAttributeValue();
    public override void ResolveEntity() => source.ResolveEntity();
    public override void Close() => source.Close();
}
