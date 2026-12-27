using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ProcessamentoSalarial.Internal;

/// <summary>
/// Serializa documentos XML para texto UTF-8 sem BOM, indentado e com declaração XML.
/// </summary>
internal static class XmlDocumentSerializer
{
    internal static string Serializar(XDocument documento)
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true
        };

        using (var writer = XmlWriter.Create(stream, settings))
            documento.Save(writer);

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
