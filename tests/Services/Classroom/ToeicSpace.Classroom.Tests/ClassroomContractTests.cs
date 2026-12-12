using System.Text.Json;
using ToeicSpace.Classroom.API.Contracts.ClassroomMaterials;
using ToeicSpace.Classroom.API.Contracts.GoogleMeet;
using ToeicSpace.Classroom.API.Contracts.Posts;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.Application.DTOs.ClassroomMaterials;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public sealed class ClassroomContractTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Post_flags_require_explicit_values_and_accept_false()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PostPinRequest>("{}", Json));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PostPermissionRequest>("{}", Json));
        Assert.False(JsonSerializer.Deserialize<PostPinRequest>("""{"isPinned":false}""", Json)!.IsPinned);
        Assert.False(JsonSerializer.Deserialize<PostPermissionRequest>("""{"allowReplies":false}""", Json)!.AllowReplies);
    }

    [Fact]
    public void Created_download_and_connection_responses_keep_their_wire_names()
    {
        var id = Guid.NewGuid();
        Assert.Equal(JsonSerializer.Serialize(new { id }, Json), JsonSerializer.Serialize(new PostCreatedResponse(id), Json));
        Assert.Equal("""{"url":"test"}""", JsonSerializer.Serialize(new PostAttachmentDownloadResponse("test"), Json));
        Assert.Equal("""{"authorizationUrl":"test"}""", JsonSerializer.Serialize(new GoogleAuthorizationResponse("test"), Json));
        Assert.Equal("""{"connected":true}""", JsonSerializer.Serialize(new GoogleConnectedResponse(true), Json));
    }

    [Fact]
    public void Material_requests_preserve_optional_fields_and_status()
    {
        const string body = """{"title":"Lesson","kind":"Link","externalUrl":"https://example.org","status":"Draft"}""";
        var request = JsonSerializer.Deserialize<ClassroomMaterialRequest>(body, Json)!;
        var edit = JsonSerializer.Deserialize<ClassroomMaterialEditRequest>(body, Json)!;
        Assert.Equal("Link", request.Kind);
        Assert.Equal(request.ExternalUrl, edit.ExternalUrl);
        Assert.Null(request.ClassSessionId);
        Assert.Null(edit.ObjectKey);
        Assert.Equal("Draft", edit.Status);
        Assert.Equal("""{"downloadUrl":"test"}""", JsonSerializer.Serialize(new MaterialDownloadResponse("test"), Json));
    }

    [Fact]
    public void Controllers_have_no_nested_contracts_and_application_does_not_reference_api()
    {
        var api = typeof(ClassPostsController).Assembly;
        Assert.DoesNotContain(api.GetTypes(), t => t.IsNestedPublic && t.DeclaringType?.Namespace == typeof(ClassPostsController).Namespace);
        Assert.DoesNotContain(typeof(ClassroomMaterialDto).Assembly.GetReferencedAssemblies(), x => x.Name == api.GetName().Name);
    }
}
