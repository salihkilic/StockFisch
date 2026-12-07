using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFisch.Api.Data;

namespace StockFisch.Api.Tests;

[Collection(PartsApiCollection.Name)]
public sealed class PlacesApiTests(PartsApiFixture fixture) : IAsyncLifetime
{
    private HttpClient Client => fixture.CreateClient();

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(DatabaseFactAttribute.Variable) is { Length: > 0 }) await fixture.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private record PlaceJson(int Id, string Name, long Pieces);
    private record ExistingPlaceJson(int Id, string Name);
    private record ErrorJson(string Code, string Message, ExistingPlaceJson? ExistingPlace, long? Pieces);
    private record ErrorsJson(List<ErrorJson> Errors);

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    private static StringContent NameBody(string name) =>
        Body(System.Text.Json.JsonSerializer.Serialize(new { name }));

    private Task<HttpResponseMessage> Add(string name) => Client.PostAsync("/api/places", NameBody(name));

    private async Task<PlaceJson> AddOk(string name)
    {
        var response = await Add(name);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PlaceJson>())!;
    }

    private Task<HttpResponseMessage> Rename(int id, string name) => Client.PutAsync($"/api/places/{id}", NameBody(name));

    private async Task<List<PlaceJson>> List() => (await Client.GetFromJsonAsync<List<PlaceJson>>("/api/places"))!;

    private static async Task<List<ErrorJson>> Errors(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorsJson>())!.Errors;

    /// <summary>Puts a part with these pieces in the place, straight into the database.</summary>
    private async Task SeedCount(int placeId, string articleNumber, int count)
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StockFischDb>();
        var part = new Part { ArticleNumber = articleNumber, ArticleNumberKey = articleNumber.ToUpperInvariant(), Name = "Part " + articleNumber };
        db.Parts.Add(part);
        await db.SaveChangesAsync();
        db.PartCounts.Add(new PartCount { PartId = part.Id, PlaceId = placeId, Count = count });
        await db.SaveChangesAsync();
    }

    private async Task<int> CountPlaces()
    {
        using var scope = fixture.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<StockFischDb>().Places.CountAsync();
    }

    [DatabaseFact]
    public async Task No_places_lists_an_empty_array()
    {
        Assert.Equal("[]", await Client.GetStringAsync("/api/places"));
    }

    [DatabaseFact]
    public async Task A_place_is_added_tidied_and_listed_with_no_pieces()
    {
        var place = await AddOk("  Sorting\r\nbox 3\n");
        Assert.Equal("Sorting box 3", place.Name);
        Assert.Equal(0, place.Pieces);
        Assert.Equal([place], await List());
    }

    [DatabaseFact]
    public async Task Places_are_listed_ignoring_case_with_accents_filed_by_their_plain_letter()
    {
        foreach (var name in new[] { "Pappe", "Box 3", "Ölkiste", "box 2", "Oben" }) await AddOk(name);
        Assert.Equal(["box 2", "Box 3", "Oben", "Ölkiste", "Pappe"], (await List()).Select(p => p.Name));
    }

    [DatabaseFact]
    public async Task An_empty_name_is_refused()
    {
        foreach (var body in new[] { """{"name":" \r\n "}""", "{}", """{"name":5}""", "[]", "not json", "" })
        {
            var response = await Client.PostAsync("/api/places", Body(body));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = Assert.Single(await Errors(response));
            Assert.Equal("placeNameRequired", error.Code);
            Assert.Equal("A place needs a name.", error.Message);
        }
        Assert.Equal(0, await CountPlaces());
    }

    [DatabaseFact]
    public async Task A_name_of_100_characters_is_accepted_and_101_refused()
    {
        await AddOk(string.Concat(Enumerable.Repeat("😀", 100)));
        var response = await Add(new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("placeNameTooLong", error.Code);
        Assert.Contains("100", error.Message);
        Assert.Equal(1, await CountPlaces());
    }

    [DatabaseFact]
    public async Task A_name_taken_in_other_case_is_refused_naming_the_existing_place()
    {
        var existing = await AddOk("Box 3");
        var response = await Add("box 3");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("placeNameTaken", error.Code);
        Assert.Equal("There is already a place named \"Box 3\".", error.Message);
        Assert.Equal(new ExistingPlaceJson(existing.Id, "Box 3"), error.ExistingPlace);
        Assert.Equal(1, await CountPlaces());
    }

    [DatabaseFact]
    public async Task Renaming_to_its_own_name_in_other_case_is_accepted_and_keeps_counts()
    {
        var place = await AddOk("Box 3");
        await SeedCount(place.Id, "1", 30);
        var response = await Rename(place.Id, "BOX 3 ");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new PlaceJson(place.Id, "BOX 3", 30), await response.Content.ReadFromJsonAsync<PlaceJson>());
        Assert.Equal([new PlaceJson(place.Id, "BOX 3", 30)], await List());
    }

    [DatabaseFact]
    public async Task Renaming_to_another_places_name_is_refused()
    {
        var a = await AddOk("Box 3");
        var b = await AddOk("Bulk");
        var response = await Rename(b.Id, "box 3");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("placeNameTaken", error.Code);
        Assert.Equal(a.Id, error.ExistingPlace?.Id);
        Assert.Contains(await List(), p => p.Id == b.Id && p.Name == "Bulk");

        var empty = await Rename(b.Id, "");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("placeNameRequired", Assert.Single(await Errors(empty)).Code);
    }

    [DatabaseFact]
    public async Task An_unknown_place_is_gone()
    {
        var rename = await Rename(999999, "");
        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
        var error = Assert.Single(await Errors(rename));
        Assert.Equal(("placeGone", "This place no longer exists."), (error.Code, error.Message));

        var remove = await Client.DeleteAsync("/api/places/999999");
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        Assert.Equal("placeGone", Assert.Single(await Errors(remove)).Code);
    }

    [DatabaseFact]
    public async Task An_empty_place_is_removed()
    {
        var place = await AddOk("Box 3");
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/places/{place.Id}")).StatusCode);
        Assert.Empty(await List());
    }

    [DatabaseFact]
    public async Task A_place_with_counts_is_not_removed()
    {
        var place = await AddOk("Box 3");
        await SeedCount(place.Id, "1", 1000);
        await SeedCount(place.Id, "2", 230);

        var response = await Client.DeleteAsync($"/api/places/{place.Id}");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("placeNotEmpty", error.Code);
        Assert.Equal(1230, error.Pieces);
        Assert.Equal("\"Box 3\" still holds 1,230 pieces, so it can't be removed.", error.Message);
        Assert.Equal([new PlaceJson(place.Id, "Box 3", 1230)], await List());
    }
}
