using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace StockFisch.Api.Tests;

[Collection(PartsApiCollection.Name)]
public sealed class CountsApiTests(PartsApiFixture fixture) : IAsyncLifetime
{
    private HttpClient Client => fixture.CreateClient();

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(DatabaseFactAttribute.Variable) is { Length: > 0 }) await fixture.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private record IdJson(int Id);
    private record PlaceJson(int Id, string Name, long Pieces);
    private record PartListJson(int Id, string ArticleNumber, string Name, long Total);
    private record PartPlaceJson(int PlaceId, string Name, int Count);
    private record PartDetailJson(int Id, string ArticleNumber, string Name, long Total, List<PartPlaceJson> Places);
    private record AddedJson(int PartId, string ArticleNumber, int PlaceId, string PlaceName, int Count);
    private record ErrorJson(string Code, string Message, int? Current);
    private record ErrorsJson(List<ErrorJson> Errors);

    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    private async Task<int> AddPart(string articleNumber, string name = "Part")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(articleNumber), "articleNumber" },
            { new StringContent(name), "name" },
        };
        var response = await Client.PostAsync("/api/parts", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdJson>())!.Id;
    }

    private async Task<int> AddPlace(string name)
    {
        var response = await Client.PostAsync("/api/places", Json(new { name }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IdJson>())!.Id;
    }

    private Task<HttpResponseMessage> Add(object body) => Client.PostAsync("/api/counts", Json(body));

    private Task<HttpResponseMessage> Set(int partId, int placeId, object count) =>
        Client.PutAsync($"/api/counts/{partId}/{placeId}", Json(new { count }));

    private async Task<PartDetailJson> Detail(int partId) =>
        (await Client.GetFromJsonAsync<PartDetailJson>($"/api/parts/{partId}"))!;

    private static async Task<List<ErrorJson>> Errors(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorsJson>())!.Errors;

    [DatabaseFact]
    public async Task Adding_creates_a_count_and_adding_again_sums()
    {
        var part = await AddPart("30147");
        var place = await AddPlace("Sorting box 3");

        var first = await Add(new { placeId = place, partId = part, count = "12" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(new AddedJson(part, "30147", place, "Sorting box 3", 12), await first.Content.ReadFromJsonAsync<AddedJson>());

        var second = await Add(new { placeId = place, partId = part, count = " 018 " });
        Assert.Equal(30, (await second.Content.ReadFromJsonAsync<AddedJson>())!.Count);
        Assert.Equal(30, (await Detail(part)).Total);
    }

    [DatabaseFact]
    public async Task Missing_place_and_part_and_a_bad_count_give_all_three_errors_in_order()
    {
        var response = await Add(new { placeId = (int?)null, count = "1,000" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await Errors(response);
        Assert.Equal(["placeRequired", "partRequired", "addCountInvalid"], errors.Select(e => e.Code));
        Assert.Equal(
            ["A place must be picked.", "A part must be picked.", "Enter a whole number from 1 to 100,000."],
            errors.Select(e => e.Message));
    }

    [DatabaseFact]
    public async Task A_gone_place_and_part_answer_404_and_nothing_changes()
    {
        var part = await AddPart("1");
        var place = await AddPlace("Box");
        var response = await Add(new { placeId = place + 1000, partId = part + 1000, count = 5 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["placeGone", "partGone"], (await Errors(response)).Select(e => e.Code));

        var partOnly = await Add(new { placeId = place, partId = part + 1000, count = "5" });
        Assert.Equal(HttpStatusCode.NotFound, partOnly.StatusCode);
        Assert.Equal(["partGone"], (await Errors(partOnly)).Select(e => e.Code));
        Assert.Equal(0, (await Detail(part)).Total);

        var emptyCount = await Add(new { placeId = place, partId = part + 1000, count = "" });
        Assert.Equal(HttpStatusCode.NotFound, emptyCount.StatusCode);
        Assert.Equal(["partGone"], (await Errors(emptyCount)).Select(e => e.Code));

        var placeText = await Add(new { placeId = place + 1000, partId = part, count = "abc" });
        Assert.Equal(HttpStatusCode.NotFound, placeText.StatusCode);
        Assert.Equal(["placeGone"], (await Errors(placeText)).Select(e => e.Code));

        var noPart = await Add(new { placeId = place + 1000, count = "5" });
        Assert.Equal(HttpStatusCode.NotFound, noPart.StatusCode);
        Assert.Equal(["placeGone"], (await Errors(noPart)).Select(e => e.Code));

        var invalid = await Add(new { placeId = place, partId = part, count = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(["addCountInvalid"], (await Errors(invalid)).Select(e => e.Code));
        Assert.Equal(0, (await Detail(part)).Total);
    }

    [DatabaseFact]
    public async Task An_add_over_the_limit_is_refused_with_the_current_count()
    {
        var part = await AddPart("1");
        var place = await AddPlace("Box 3");
        Assert.Equal(HttpStatusCode.OK, (await Set(part, place, "999990")).StatusCode);

        var over = await Add(new { placeId = place, partId = part, count = "11" });
        Assert.Equal(HttpStatusCode.Conflict, over.StatusCode);
        var error = Assert.Single(await Errors(over));
        Assert.Equal("countOverLimit", error.Code);
        Assert.Equal(999_990, error.Current);
        Assert.Equal("A part can have at most 1,000,000 in one place; Box 3 has 999,990 of it now.", error.Message);
        Assert.Equal(999_990, (await Detail(part)).Total);

        var exact = await Add(new { placeId = place, partId = part, count = "10" });
        Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
        Assert.Equal(1_000_000, (await exact.Content.ReadFromJsonAsync<AddedJson>())!.Count);
    }

    [DatabaseFact]
    public async Task Setting_saves_the_exact_value_and_0_removes_the_place()
    {
        var part = await AddPart("1");
        var place = await AddPlace("Box");
        await Add(new { placeId = place, partId = part, count = "50" });

        var set = await Set(part, place, " 7 ");
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var detail = (await set.Content.ReadFromJsonAsync<PartDetailJson>())!;
        Assert.Equal(7, detail.Total);
        Assert.Equal([new PartPlaceJson(place, "Box", 7)], detail.Places);

        Assert.Equal(HttpStatusCode.BadRequest, (await Set(part, place, "1000001")).StatusCode);
        var refused = await Set(part, place, "x");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("setCountInvalid", Assert.Single(await Errors(refused)).Code);
        Assert.Equal(HttpStatusCode.BadRequest, (await Set(part, place, 5)).StatusCode);
        Assert.Equal(7, (await Detail(part)).Total);

        var zero = await Set(part, place, "0");
        Assert.Equal(HttpStatusCode.OK, zero.StatusCode);
        var emptied = (await zero.Content.ReadFromJsonAsync<PartDetailJson>())!;
        Assert.Equal(0, emptied.Total);
        Assert.Empty(emptied.Places);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/places/{place}")).StatusCode);
    }

    [DatabaseFact]
    public async Task Setting_checks_part_then_place_then_count()
    {
        var part = await AddPart("1");
        var place = await AddPlace("Box");

        var placeGone = await Set(part, place + 1000, "abc");
        Assert.Equal(HttpStatusCode.NotFound, placeGone.StatusCode);
        Assert.Equal(["placeGone"], (await Errors(placeGone)).Select(e => e.Code));

        var partGone = await Set(part + 1000, place + 1000, "abc");
        Assert.Equal(HttpStatusCode.NotFound, partGone.StatusCode);
        Assert.Equal(["partGone"], (await Errors(partGone)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task Parts_carry_totals_and_a_part_lists_its_places_in_place_order()
    {
        var bolt = await AddPart("2", "Bolt");
        var spring = await AddPart("10", "Spring");
        var pappe = await AddPlace("Pappe");
        var oel = await AddPlace("Ölkiste");
        var oben = await AddPlace("oben");
        await Add(new { placeId = pappe, partId = bolt, count = "200" });
        await Add(new { placeId = oel, partId = bolt, count = "1000" });
        await Add(new { placeId = oben, partId = bolt, count = "30" });

        var list = (await Client.GetFromJsonAsync<List<PartListJson>>("/api/parts"))!;
        Assert.Equal([new PartListJson(bolt, "2", "Bolt", 1230), new PartListJson(spring, "10", "Spring", 0)], list);

        var detail = await Detail(bolt);
        Assert.Equal(1230, detail.Total);
        Assert.Equal(["oben", "Ölkiste", "Pappe"], detail.Places.Select(p => p.Name));
        Assert.Equal([30, 1000, 200], detail.Places.Select(p => p.Count));

        var empty = await Detail(spring);
        Assert.Equal(0, empty.Total);
        Assert.Empty(empty.Places);

        var unknown = await Client.GetAsync($"/api/parts/{spring + 1000}");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(["partGone"], (await Errors(unknown)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task Deleting_a_part_removes_its_counts()
    {
        var part = await AddPart("1");
        var other = await AddPart("2");
        var place = await AddPlace("Box");
        await Add(new { placeId = place, partId = part, count = "40" });
        await Add(new { placeId = place, partId = other, count = "2" });

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/parts/{part}")).StatusCode);
        var places = (await Client.GetFromJsonAsync<List<PlaceJson>>("/api/places"))!;
        Assert.Equal(2, Assert.Single(places).Pieces);
    }
}
