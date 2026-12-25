using System.Text.Json;
using System.Text.Encodings.Web;

namespace Atrament.Core;

public sealed partial class Workspace
{
    // Export only the named canonical tables. Local application paths are not workspace content.
    public void ExportJson(string path)
    {
        var temp=Path.GetFullPath(path)+"."+Guid.NewGuid()+".tmp";
        try
        {
            using (var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
            {
                using var tx=db.BeginTransaction(deferred:true);
                using (var writer=new Utf8JsonWriter(file,new JsonWriterOptions
                    {Indented=true,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping}))
                {
                    writer.WriteStartObject();
                    writer.WriteString("format","Atrament");
                    writer.WriteNumber("schema",SchemaVersion);
                    var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var tcmd = Command("SELECT name FROM sqlite_master WHERE type='table'"))
                    {
                        tcmd.Transaction = tx;
                        using var tr = tcmd.ExecuteReader();
                        while (tr.Read()) existingTables.Add(tr.GetString(0));
                    }
                    foreach (var table in new[]{"workspace","worlds","pages","blocks","text_links","details","facts","detail_history","assets","asset_text","app_data","scenarios","overrides","redirects","block_redirects","layouts","revisions","annotations","pdf_marks","pins"})
                    {
                        writer.WriteStartArray(table);
                        if (!existingTables.Contains(table)) { writer.WriteEndArray(); continue; }
                        using var cmd=Command("SELECT * FROM "+table+" ORDER BY rowid");
                        cmd.Transaction=tx;
                        using var rows=cmd.ExecuteReader();
                        while (rows.Read())
                        {
                            writer.WriteStartObject();
                            for (int i=0;i<rows.FieldCount;i++)
                            {
                                var key=rows.GetName(i);
                                switch (rows.GetValue(i))
                                {
                                    case DBNull: writer.WriteNull(key); break;
                                    case long number: writer.WriteNumber(key,number); break;
                                    case double coordinate: writer.WriteNumber(key,coordinate); break;
                                    case string value when key is "snapshot" or "styles" or "urls" or "cell_styles" or "presentation" or "world" or "binding" or "baseline" or "proposed" or "design" or "payload" || table=="layouts" && key=="data":
                                        writer.WritePropertyName(key);
                                        using (var nested=JsonDocument.Parse(value)) nested.RootElement.WriteTo(writer);
                                        break;
                                    case string value: writer.WriteString(key,value); break;
                                    case byte[] bytes: writer.WriteBase64String(key,bytes); break;
                                    default: throw new InvalidDataException();
                                }
                            }
                            writer.WriteEndObject();
                            writer.Flush();
                        }
                        writer.WriteEndArray();
                    }
                    writer.WriteEndObject();
                }
                file.Flush(true);
                tx.Commit();
            }
            File.Move(temp,path,false);
        }
        finally { File.Delete(temp); }
    }
}
