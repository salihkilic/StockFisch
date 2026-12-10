using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using StockFisch.Api.Data;

namespace StockFisch.Api.Tests;

[Collection(PartsApiCollection.Name)]
public sealed class PartsApiTests(PartsApiFixture fixture) : IAsyncLifetime
{
    private HttpClient Client => fixture.CreateClient();

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(DatabaseFactAttribute.Variable) is { Length: > 0 }) await fixture.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private record PhotoSize(int Width, int Height, int Version);
    private record PartJson(int Id, string ArticleNumber, string Name, PhotoSize? Photo);
    private record ExistingPartJson(string ArticleNumber, string Name);
    private record ErrorJson(string Code, string Message, ExistingPartJson? ExistingPart);
    private record ErrorsJson(List<ErrorJson> Errors);

    private static MultipartFormDataContent Form(string? articleNumber, string? name, byte[]? photo = null, string fileName = "photo.png", string contentType = "image/png")
    {
        var form = new MultipartFormDataContent();
        if (articleNumber is not null) form.Add(new StringContent(articleNumber, Encoding.UTF8), "articleNumber");
        if (name is not null) form.Add(new StringContent(name, Encoding.UTF8), "name");
        if (photo is not null)
        {
            var file = new ByteArrayContent(photo);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "photo", fileName);
        }
        return form;
    }

    private async Task<HttpResponseMessage> Add(string? articleNumber, string? name, byte[]? photo = null, string fileName = "photo.png") =>
        await Client.PostAsync("/api/parts", Form(articleNumber, name, photo, fileName));

    private async Task<PartJson> AddOk(string articleNumber, string name, byte[]? photo = null)
    {
        var response = await Add(articleNumber, name, photo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PartJson>())!;
    }

    private static async Task<List<ErrorJson>> Errors(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorsJson>())!.Errors;

    private async Task<List<PartJson>> List() =>
        (await Client.GetFromJsonAsync<List<PartJson>>("/api/parts"))!;

    [DatabaseFact]
    public async Task An_empty_catalogue_lists_no_parts()
    {
        Assert.Empty(await List());
    }

    [DatabaseFact]
    public async Task A_part_without_a_photo_is_added_and_listed()
    {
        var part = await AddOk("35A", "Bolt");

        Assert.Equal("35A", part.ArticleNumber);
        Assert.Equal("Bolt", part.Name);
        Assert.Null(part.Photo);
        var listed = Assert.Single(await List());
        Assert.Equal(part, listed);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/thumbnail")).StatusCode);
    }

    [DatabaseFact]
    public async Task The_raw_json_has_the_interface_shape()
    {
        await AddOk("1", "Plain");
        var json = await Client.GetStringAsync("/api/parts");
        using var doc = JsonDocument.Parse(json);
        var part = doc.RootElement[0];
        Assert.Equal(["id", "articleNumber", "name", "photo", "total"], part.EnumerateObject().Select(p => p.Name));
        Assert.Equal(JsonValueKind.Null, part.GetProperty("photo").ValueKind);
        Assert.Equal(0, part.GetProperty("total").GetInt64());
    }

    [DatabaseFact]
    public async Task A_photo_has_width_height_and_version_0_in_the_raw_json()
    {
        var created = await Add("1", "Cam", TestImages.Png(30, 20));
        using (var doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync()))
        {
            var photo = doc.RootElement.GetProperty("photo");
            Assert.Equal(["width", "height", "version"], photo.EnumerateObject().Select(p => p.Name));
            Assert.Equal(0, photo.GetProperty("version").GetInt32());
        }

        using var listed = JsonDocument.Parse(await Client.GetStringAsync("/api/parts"));
        var listedPhoto = listed.RootElement[0].GetProperty("photo");
        Assert.Equal(["width", "height", "version"], listedPhoto.EnumerateObject().Select(p => p.Name));
        Assert.Equal(30, listedPhoto.GetProperty("width").GetInt32());
        Assert.Equal(20, listedPhoto.GetProperty("height").GetInt32());
        Assert.Equal(0, listedPhoto.GetProperty("version").GetInt32());
    }

    [DatabaseFact]
    public async Task Photo_and_thumbnail_ignore_a_query_and_are_not_cached()
    {
        var part = await AddOk("1", "Cam", TestImages.Png(30, 20));
        foreach (var address in new[] { $"/api/parts/{part.Id}/photo?v=0", $"/api/parts/{part.Id}/thumbnail?v=7&x=y" })
        {
            var response = await Client.GetAsync(address);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoCache, address);
        }
    }

    [DatabaseFact]
    public async Task A_part_with_a_photo_serves_its_photo_and_preview()
    {
        var png = TestImages.Png(300, 200);
        var part = await AddOk("31982", "Spring cam", png);

        Assert.Equal(new PhotoSize(300, 200, 0), part.Photo);

        var photo = await Client.GetAsync($"/api/parts/{part.Id}/photo");
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal("image/png", photo.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await photo.Content.ReadAsByteArrayAsync());

        var thumbnail = await Client.GetAsync($"/api/parts/{part.Id}/thumbnail");
        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        Assert.Equal("image/png", thumbnail.Content.Headers.ContentType?.MediaType);
        var info = TestImages.Identify(await thumbnail.Content.ReadAsByteArrayAsync());
        Assert.Equal((128, 85), (info.Width, info.Height));
    }

    [DatabaseFact]
    public async Task A_jpeg_is_served_as_jpeg()
    {
        var part = await AddOk("2", "Block", TestImages.Jpeg(50, 40));
        var photo = await Client.GetAsync($"/api/parts/{part.Id}/photo");
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
    }

    [DatabaseFact]
    public async Task A_png_over_2_MB_is_shrunk_and_served_as_png()
    {
        var original = TestImages.NoisyPng(1200, 800);
        Assert.True(original.Length > 2_097_152);

        var part = await AddOk("3", "Base plate", original);

        var response = await Client.GetAsync($"/api/parts/{part.Id}/photo");
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length <= 2_097_152);
        var info = TestImages.Identify(bytes);
        Assert.Equal(SKEncodedImageFormat.Png, info.Format);
        Assert.Equal(new PhotoSize(info.Width, info.Height, 0), part.Photo);
        Assert.True(info.Width < 1200);
        Assert.Equal(part.Photo, Assert.Single(await List()).Photo);
    }

    [DatabaseFact]
    public async Task Line_breaks_and_spaces_are_tidied_and_case_is_kept()
    {
        var part = await AddOk(" 35a \n", "Bolt\r\n");
        Assert.Equal("35a", part.ArticleNumber);
        Assert.Equal("Bolt", part.Name);

        var inner = await AddOk("a\r\nb", " x\ry ");
        Assert.Equal("a b", inner.ArticleNumber);
        Assert.Equal("x y", inner.Name);
    }

    [DatabaseFact]
    public async Task Fields_of_only_line_breaks_and_spaces_are_required()
    {
        var response = await Add(" \r\n \n", "\r \n ");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await Errors(response);
        Assert.Equal(["articleNumberRequired", "nameRequired"], errors.Select(e => e.Code));
        Assert.Equal("Article number is required.", errors[0].Message);
        Assert.Equal("Name is required.", errors[1].Message);
        Assert.Equal(0, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task Missing_fields_are_required()
    {
        var response = await Add(null, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["articleNumberRequired", "nameRequired"], (await Errors(response)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task A_body_that_is_not_a_form_is_refused()
    {
        var response = await Client.PostAsync("/api/parts", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["articleNumberRequired", "nameRequired"], (await Errors(response)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task Length_limits_count_emoji_as_one()
    {
        var number20 = string.Concat(Enumerable.Repeat("👨‍👩‍👧", 20));
        var name100 = string.Concat(Enumerable.Repeat("😀", 100));
        var part = await AddOk(number20, name100);
        Assert.Equal(number20, part.ArticleNumber);
        Assert.Equal(name100, part.Name);

        var response = await Add(number20 + "1", name100 + "x");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await Errors(response);
        Assert.Equal(["articleNumberTooLong", "nameTooLong"], errors.Select(e => e.Code));
        Assert.Equal("Article number has at most 20 characters.", errors[0].Message);
        Assert.Equal("Name has at most 100 characters.", errors[1].Message);
        Assert.Equal(1, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task Very_long_fields_are_too_long()
    {
        var response = await Add(new string('1', 200_000), new string('n', 200_000));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["articleNumberTooLong", "nameTooLong"], (await Errors(response)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task A_taken_article_number_in_other_case_is_refused_naming_the_existing_part()
    {
        await AddOk("35a", "Bolt");

        var response = await Add(" 35A", "Other bolt");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("articleNumberTaken", error.Code);
        Assert.Equal("Article number \"35a\" is already in the catalogue: Bolt.", error.Message);
        Assert.Equal(new ExistingPartJson("35a", "Bolt"), error.ExistingPart);
        Assert.Equal(1, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task Two_parts_may_share_a_name()
    {
        await AddOk("1", "Bolt");
        await AddOk("2", "Bolt");
        Assert.Equal(2, (await List()).Count);
    }

    [DatabaseFact]
    public async Task Several_reasons_give_one_error_each_with_the_taken_number_first()
    {
        await AddOk("35A", "Bolt");

        var response = await Add("35a", "", Encoding.UTF8.GetBytes("not a photo"), "notes.txt");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["articleNumberTaken", "nameRequired", "photoType"], (await Errors(response)).Select(e => e.Code));
        Assert.Equal(1, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task A_20_MB_non_image_with_an_empty_name_gives_three_errors_not_413()
    {
        var response = await Add("4", "", new byte[20 * 1024 * 1024], "big.bin");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["nameRequired", "photoType", "photoTooLarge"], (await Errors(response)).Select(e => e.Code));
        Assert.Equal("Only JPEG, PNG and WebP photos are accepted.", (await Errors(await Add("4", "", [1], "x.bin")))[1].Message);
    }

    [DatabaseFact]
    public async Task A_photo_of_exactly_10_MB_is_accepted_and_one_byte_more_is_too_large()
    {
        var png = TestImages.Png(300, 200);
        var exact = await AddOk("5", "Exact", TestImages.PadPng(png, 10_485_760));
        Assert.NotNull(exact.Photo); // over 2 MB, so shrunk
        Assert.True(exact.Photo.Width < 300);

        var response = await Add("6", "Over", TestImages.PadPng(png, 10_485_761));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single(await Errors(response));
        Assert.Equal("photoTooLarge", error.Code);
        Assert.Equal("A photo may be at most 10 MB.", error.Message);
    }

    [DatabaseFact]
    public async Task A_bad_photo_with_valid_fields_saves_nothing()
    {
        var response = await Add("7", "Gear", TestImages.Gif(20, 20), "gear.png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["photoType"], (await Errors(response)).Select(e => e.Code));
        Assert.Equal(0, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task An_empty_file_input_counts_as_no_photo_but_an_empty_named_file_is_refused()
    {
        var part = await AddWithEmptyFileInput("8", "No photo");
        Assert.Null(part.Photo);

        var form = Form("9", "Empty file");
        var file = new ByteArrayContent([]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "photo", "empty.png");
        var response = await Client.PostAsync("/api/parts", form);
        Assert.Equal(["photoType"], (await Errors(response)).Select(e => e.Code));
    }

    [DatabaseFact]
    public async Task An_empty_named_jpg_gives_photoType_and_saves_nothing()
    {
        var form = Form("9", "Empty file");
        var file = new ByteArrayContent([]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "photo", "empty.jpg");
        var response = await Client.PostAsync("/api/parts", form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["photoType"], (await Errors(response)).Select(e => e.Code));
        Assert.Equal(0, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task The_photo_is_judged_by_its_contents_not_its_name_or_type()
    {
        var png = TestImages.Png(30, 20);
        var saved = await Client.PostAsync("/api/parts", Form("1", "Cam", png, "photo.jpg", "image/jpeg"));
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var part = (await saved.Content.ReadFromJsonAsync<PartJson>())!;
        Assert.Equal(new PhotoSize(30, 20, 0), part.Photo);
        var photo = await Client.GetAsync($"/api/parts/{part.Id}/photo");
        Assert.Equal("image/png", photo.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await photo.Content.ReadAsByteArrayAsync());

        var text = await Client.PostAsync("/api/parts", Form("2", "Notes", Encoding.UTF8.GetBytes("Not a photo."), "photo.jpg", "image/jpeg"));
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        var error = Assert.Single(await Errors(text));
        Assert.Equal(("photoType", "Only JPEG, PNG and WebP photos are accepted."), (error.Code, error.Message));
        Assert.Equal(1, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task A_photo_saved_before_is_served_unchanged_also_after_an_edit_without_a_photo()
    {
        // A part as an earlier version stored it: its photo, preview and size are never recomputed.
        var photoBytes = TestImages.WithJpegOrientation(TestImages.Jpeg(60, 40), 6);
        var thumbnailBytes = TestImages.Png(13, 9);
        int id;
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StockFischDb>();
            var stored = new Part
            {
                ArticleNumber = "31982",
                ArticleNumberKey = "31982",
                Name = "Old cam",
                Photo = photoBytes,
                PhotoContentType = "image/jpeg",
                PhotoWidth = 60,
                PhotoHeight = 40,
                Thumbnail = thumbnailBytes,
                PhotoVersion = 3,
            };
            db.Parts.Add(stored);
            await db.SaveChangesAsync();
            id = stored.Id;
        }

        async Task AssertAsStored(string name)
        {
            Assert.Equal(new PartJson(id, "31982", name, new PhotoSize(60, 40, 3)), Assert.Single(await List()));
            var photo = await Client.GetAsync($"/api/parts/{id}/photo");
            Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
            Assert.Equal(photoBytes, await photo.Content.ReadAsByteArrayAsync());
            Assert.Equal(thumbnailBytes, await Client.GetByteArrayAsync($"/api/parts/{id}/thumbnail"));
        }

        await AssertAsStored("Old cam");
        var edited = await EditOk(id, "31982", "Renamed cam");
        Assert.Equal(new PhotoSize(60, 40, 3), edited.Photo);
        await AssertAsStored("Renamed cam");
    }

    private async Task<PartJson> AddWithEmptyFileInput(string articleNumber, string name)
    {
        // An empty file input: no file name and no bytes.
        var form = Form(articleNumber, name);
        var file = new ByteArrayContent([]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        file.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"photo\"", FileName = "\"\"" };
        form.Add(file);
        var response = await Client.PostAsync("/api/parts", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PartJson>())!;
    }

    [DatabaseFact]
    public async Task The_list_is_in_natural_order()
    {
        string[] numbers = ["A1", "135A", "35.1", "35B", "35-1", "035", "35", "35 1", "31982", "130593", "1A", "35a2"];
        foreach (var number in numbers) await AddOk(number, "Part " + number);

        var listed = (await List()).Select(p => p.ArticleNumber);

        Assert.Equal(["1A", "035", "35", "35 1", "35-1", "35.1", "35a2", "35B", "135A", "31982", "130593", "A1"], listed);
    }

    [DatabaseFact]
    public async Task Unknown_parts_have_no_photo()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/api/parts/999999/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/api/parts/999999/thumbnail")).StatusCode);
    }

    // Editing a part (PUT /api/parts/{id}).

    private static MultipartFormDataContent EditForm(string? articleNumber, string? name, byte[]? photo = null, string? removePhoto = null, string fileName = "photo.png")
    {
        var form = Form(articleNumber, name, photo, fileName);
        if (removePhoto is not null) form.Add(new StringContent(removePhoto, Encoding.UTF8), "removePhoto");
        return form;
    }

    private async Task<HttpResponseMessage> Edit(int id, string? articleNumber, string? name, byte[]? photo = null, string? removePhoto = null, string fileName = "photo.png") =>
        await Client.PutAsync($"/api/parts/{id}", EditForm(articleNumber, name, photo, removePhoto, fileName));

    private async Task<PartJson> EditOk(int id, string articleNumber, string name, byte[]? photo = null, string? removePhoto = null)
    {
        var response = await Edit(id, articleNumber, name, photo, removePhoto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PartJson>())!;
    }

    private async Task AssertUnchanged(PartJson before)
    {
        var stored = await fixture.FindPartAsync(before.Id);
        Assert.NotNull(stored);
        Assert.Equal(before, Assert.Single(await List(), p => p.Id == before.Id));
        if (before.Photo is not null) Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/parts/{before.Id}/photo")).StatusCode);
    }

    [DatabaseFact]
    public async Task Editing_saves_the_new_values_under_the_same_id_and_resorts()
    {
        var first = await AddOk("1", "Bolt");
        await AddOk("2", "Nut");

        var edited = await EditOk(first.Id, "3", "Long bolt");

        Assert.Equal(new PartJson(first.Id, "3", "Long bolt", null), edited);
        Assert.Equal(["2", "3"], (await List()).Select(p => p.ArticleNumber));
        Assert.Equal(edited, (await List())[1]);
        Assert.Equal(2, await fixture.CountPartsAsync());
    }

    [DatabaseFact]
    public async Task The_own_article_number_unchanged_or_recased_is_accepted_as_typed()
    {
        var part = await AddOk("35a", "Bolt");

        Assert.Equal("35a", (await EditOk(part.Id, "35a", "Bolt 2")).ArticleNumber);
        var recased = await EditOk(part.Id, " 35A ", "Bolt 3");
        Assert.Equal("35A", recased.ArticleNumber);
        Assert.Equal("35A", Assert.Single(await List()).ArticleNumber);
    }

    [DatabaseFact]
    public async Task An_article_number_of_another_part_is_refused_first_naming_it()
    {
        await AddOk("35a", "Bolt");
        var other = await AddOk("36", "Nut");

        var response = await Edit(other.Id, "35A", "");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var errors = await Errors(response);
        Assert.Equal(["articleNumberTaken", "nameRequired"], errors.Select(e => e.Code));
        Assert.Equal("Article number \"35a\" is already in the catalogue: Bolt.", errors[0].Message);
        Assert.Equal(new ExistingPartJson("35a", "Bolt"), errors[0].ExistingPart);
        await AssertUnchanged(other);
    }

    [DatabaseFact]
    public async Task Editing_tidies_and_checks_fields_as_adding_does()
    {
        var part = await AddOk("1", "Bolt");

        var tidied = await EditOk(part.Id, " a\r\nb ", "x\ny ");
        Assert.Equal(("a b", "x y"), (tidied.ArticleNumber, tidied.Name));

        var required = await Edit(part.Id, " \n ", "\r\n");
        Assert.Equal(HttpStatusCode.BadRequest, required.StatusCode);
        var requiredErrors = await Errors(required);
        Assert.Equal(["articleNumberRequired", "nameRequired"], requiredErrors.Select(e => e.Code));
        Assert.Equal(["Article number is required.", "Name is required."], requiredErrors.Select(e => e.Message));

        var number20 = string.Concat(Enumerable.Repeat("👨‍👩‍👧", 20));
        var name100 = string.Concat(Enumerable.Repeat("😀", 100));
        var atLimit = await EditOk(part.Id, number20, name100);
        Assert.Equal((number20, name100), (atLimit.ArticleNumber, atLimit.Name));

        var tooLong = await Edit(part.Id, number20 + "1", name100 + "x");
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        var tooLongErrors = await Errors(tooLong);
        Assert.Equal(["articleNumberTooLong", "nameTooLong"], tooLongErrors.Select(e => e.Code));
        Assert.Equal(["Article number has at most 20 characters.", "Name has at most 100 characters."], tooLongErrors.Select(e => e.Message));

        var veryLong = await Edit(part.Id, new string('1', 200_000), new string('n', 200_000));
        Assert.Equal(["articleNumberTooLong", "nameTooLong"], (await Errors(veryLong)).Select(e => e.Code));

        await AssertUnchanged(atLimit);
    }

    [DatabaseFact]
    public async Task Editing_with_a_body_that_is_not_a_form_is_refused()
    {
        var part = await AddOk("1", "Bolt");
        var response = await Client.PutAsync($"/api/parts/{part.Id}", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["articleNumberRequired", "nameRequired"], (await Errors(response)).Select(e => e.Code));
        await AssertUnchanged(part);
    }

    [DatabaseFact]
    public async Task A_bad_or_too_large_photo_is_refused_and_the_old_photo_stays()
    {
        var png = TestImages.Png(300, 200);
        var part = await AddOk("1", "Cam", png);

        var badType = await Edit(part.Id, "1", "Cam", TestImages.Gif(20, 20), removePhoto: "true");
        Assert.Equal(HttpStatusCode.BadRequest, badType.StatusCode);
        var typeError = Assert.Single(await Errors(badType));
        Assert.Equal(("photoType", "Only JPEG, PNG and WebP photos are accepted."), (typeError.Code, typeError.Message));

        var tooLarge = await Edit(part.Id, "1", "Cam", TestImages.PadPng(png, 10_485_761));
        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        var sizeError = Assert.Single(await Errors(tooLarge));
        Assert.Equal(("photoTooLarge", "A photo may be at most 10 MB."), (sizeError.Code, sizeError.Message));

        var big = await Edit(part.Id, "1", "", new byte[20 * 1024 * 1024], fileName: "big.bin");
        Assert.Equal(["nameRequired", "photoType", "photoTooLarge"], (await Errors(big)).Select(e => e.Code));

        await AssertUnchanged(part);
        Assert.Equal(png, await Client.GetByteArrayAsync($"/api/parts/{part.Id}/photo"));
    }

    [DatabaseFact]
    public async Task The_photo_is_kept_replaced_or_removed()
    {
        var png = TestImages.Png(300, 200);
        var part = await AddOk("1", "Cam", png);
        var oldThumbnail = await Client.GetByteArrayAsync($"/api/parts/{part.Id}/thumbnail");

        var kept = await EditOk(part.Id, "1", "Cam kept");
        Assert.Equal(new PhotoSize(300, 200, 0), kept.Photo);
        Assert.Equal(png, await Client.GetByteArrayAsync($"/api/parts/{part.Id}/photo"));

        var notTrue = await EditOk(part.Id, "1", "Cam", removePhoto: "yes");
        Assert.Equal(new PhotoSize(300, 200, 0), notTrue.Photo);

        var jpeg = TestImages.Jpeg(40, 60);
        var replaced = await EditOk(part.Id, "1", "Cam", jpeg, removePhoto: "true");
        Assert.Equal(new PhotoSize(40, 60, 1), replaced.Photo);
        var photo = await Client.GetAsync($"/api/parts/{part.Id}/photo");
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
        Assert.Equal(jpeg, await photo.Content.ReadAsByteArrayAsync());
        Assert.NotEqual(oldThumbnail, await Client.GetByteArrayAsync($"/api/parts/{part.Id}/thumbnail"));
        Assert.Equal(replaced, Assert.Single(await List()));

        var removed = await EditOk(part.Id, "1", "Cam", removePhoto: " TRUE ");
        Assert.Null(removed.Photo);
        Assert.Null(Assert.Single(await List()).Photo);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/thumbnail")).StatusCode);
        var stored = await fixture.FindPartAsync(part.Id);
        Assert.Equal(2, stored!.PhotoVersion);
        Assert.Null(stored.Thumbnail);

        var again = await EditOk(part.Id, "1", "Cam", TestImages.Png(10, 10));
        Assert.Equal(new PhotoSize(10, 10, 3), again.Photo);
    }

    [DatabaseFact]
    public async Task Editing_an_unknown_part_gives_only_part_gone()
    {
        await AddOk("35a", "Bolt");
        const int unknown = 999_999;

        foreach (var response in new[]
        {
            await Edit(unknown, "1", "Fine"),
            await Edit(unknown, "", ""),
            await Edit(unknown, new string('1', 30), new string('n', 200)),
            await Edit(unknown, "35A", "Taken", TestImages.Gif(5, 5)),
            await Client.PutAsync($"/api/parts/{unknown}", new StringContent("{}", Encoding.UTF8, "application/json")),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var error = Assert.Single(await Errors(response));
            Assert.Equal(("partGone", "This part no longer exists."), (error.Code, error.Message));
        }
        Assert.Equal(1, await fixture.CountPartsAsync());
    }

    // Deleting a part (DELETE /api/parts/{id}).

    private async Task<HttpResponseMessage> Delete(int id) => await Client.DeleteAsync($"/api/parts/{id}");

    [DatabaseFact]
    public async Task Deleting_removes_the_part_and_its_photo_for_good()
    {
        var part = await AddOk("1", "Cam", TestImages.Png(30, 20));
        var other = await AddOk("2", "Nut");

        var response = await Delete(part.Id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal([other], await List());
        Assert.Null(await fixture.FindPartAsync(part.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/parts/{part.Id}/thumbnail")).StatusCode);
    }

    [DatabaseFact]
    public async Task Deleting_again_gives_part_gone()
    {
        var part = await AddOk("1", "Bolt");
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(part.Id)).StatusCode);

        var again = await Delete(part.Id);

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        var error = Assert.Single(await Errors(again));
        Assert.Equal(("partGone", "This part no longer exists."), (error.Code, error.Message));
        Assert.Equal(HttpStatusCode.NotFound, (await Edit(part.Id, "1", "Bolt")).StatusCode);
    }

    [DatabaseFact]
    public async Task A_deleted_article_number_is_free_for_adding_and_editing()
    {
        var bolt = await AddOk("35a", "Bolt");
        var nut = await AddOk("36", "Nut");
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(bolt.Id)).StatusCode);

        var added = await AddOk("35A", "New bolt");
        Assert.Equal("35A", added.ArticleNumber);
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(added.Id)).StatusCode);

        var edited = await EditOk(nut.Id, "35a", "Nut");
        Assert.Equal("35a", edited.ArticleNumber);
    }

    [DatabaseFact]
    public async Task Deleting_the_last_part_leaves_an_empty_list()
    {
        var part = await AddOk("1", "Bolt");
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(part.Id)).StatusCode);
        Assert.Equal("[]", await Client.GetStringAsync("/api/parts"));
    }
}
