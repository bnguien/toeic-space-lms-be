using Microsoft.AspNetCore.Mvc.ApplicationModels;
using ToeicSpace.Classroom.API.Controllers;

namespace ToeicSpace.Classroom.API.Security;

// Keep preview endpoints out of routing and API discovery until notifications are ready.
public sealed class PostPreviewConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        var posts = application.Controllers.SingleOrDefault(c => c.ControllerType == typeof(ClassPostsController));
        if (posts != null) application.Controllers.Remove(posts);
    }
}
