using System.Text.Json;

namespace Invokable.WebService.Abstractions.Test;

public class WebServiceJsonOptionsTests
{
    [Test]
    public void SerializerOptions_serialize_camel_case_and_string_enums()
    {
        var json = JsonSerializer.Serialize(new SampleRecord
        {
            DisplayName = "Hello",
            Status = SampleStatus.Completed
        }, WebServiceJsonOptions.SerializerOptions);

        Assert.That(json, Is.EqualTo("{\"displayName\":\"Hello\",\"status\":\"Completed\"}"));
    }

    [Test]
    public void SerializerOptions_deserialize_case_insensitive_and_string_enums()
    {
        var record = JsonSerializer.Deserialize<SampleRecord>("{\"DisplayName\":\"Hello\",\"Status\":\"Completed\"}", WebServiceJsonOptions.SerializerOptions);

        Assert.That(record, Is.Not.Null);
        Assert.That(record!.DisplayName, Is.EqualTo("Hello"));
        Assert.That(record.Status, Is.EqualTo(SampleStatus.Completed));
    }

    private sealed class SampleRecord
    {
        public string DisplayName { get; set; } = string.Empty;

        public SampleStatus Status { get; set; }
    }

    private enum SampleStatus
    {
        Pending,
        Completed
    }
}
