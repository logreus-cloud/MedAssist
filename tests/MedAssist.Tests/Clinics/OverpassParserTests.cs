using MedAssist.Core.Clinics;
using Xunit;

namespace MedAssist.Tests.Clinics;

public sealed class OverpassParserTests
{
    [Fact]
    public void Parse_ParsesNodeWayRelationSkipsInvalidAndDeduplicates()
    {
        const string json = """
            {
              "elements": [
                {
                  "type": "node",
                  "id": 101,
                  "lat": 55.7558,
                  "lon": 37.6173,
                  "tags": {
                    "amenity": "clinic",
                    "name": "Поликлиника №1",
                    "addr:city": "Москва",
                    "addr:street": "ул. Тверская",
                    "addr:housenumber": "10",
                    "contact:phone": "+7 495 123-45-67",
                    "contact:website": "https://clinic1.example",
                    "opening_hours": "Mo-Fr 08:00-20:00",
                    "healthcare:speciality": "general; cardiology ; neurology"
                  }
                },
                {
                  "type": "node",
                  "id": 101,
                  "lat": 55.7558,
                  "lon": 37.6173,
                  "tags": { "amenity": "clinic", "name": "Дубликат" }
                },
                {
                  "type": "way",
                  "id": 202,
                  "center": { "lat": 55.76, "lon": 37.62 },
                  "tags": {
                    "amenity": "hospital",
                    "name:ru": "Городская больница",
                    "addr:street": "ул. Ленина",
                    "addr:housenumber": "5"
                  }
                },
                {
                  "type": "relation",
                  "id": 303,
                  "tags": { "amenity": "doctors", "name": "Без координат" }
                },
                {
                  "type": "node",
                  "id": 404,
                  "lat": 55.77,
                  "lon": 37.63,
                  "tags": { "amenity": "doctors" }
                }
              ]
            }
            """;

        var clinics = OverpassParser.Parse(json);

        Assert.Equal(3, clinics.Count);

        var first = clinics[0];
        Assert.Equal("Поликлиника №1", first.Name);
        Assert.Equal(ClinicKind.Clinic, first.Kind);
        Assert.Equal("Москва, ул. Тверская, 10", first.Address);
        Assert.Equal("+7 495 123-45-67", first.Phone);
        Assert.Equal("https://clinic1.example", first.Website);
        Assert.Equal(["general", "cardiology", "neurology"], first.Specialities);
        Assert.Equal("Кардиология", Specialities.ToDisplay("cardiology"));
        Assert.Equal("custom_spec", Specialities.ToDisplay("custom_spec"));

        Assert.Equal("Городская больница", clinics[1].Name);
        Assert.Equal(ClinicKind.Hospital, clinics[1].Kind);
        Assert.Equal("ул. Ленина, 5", clinics[1].Address);

        Assert.Equal("Без названия", clinics[2].Name);
        Assert.Equal(ClinicKind.Doctors, clinics[2].Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("{\"version\": 0.6}")]
    public void Parse_InvalidInput_ThrowsClinicSearchException(string input)
    {
        var ex = Assert.Throws<ClinicSearchException>(() => OverpassParser.Parse(input));
        Assert.Equal("Сервис карты вернул некорректный ответ", ex.Message);
    }
}
