using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pbar6.Core.Problems;
using Pbar6.Web.Hosting;
using Pbar6.Web.Scripts.Drafts;
using Pbar6.Web.Scripts.Requests;

namespace Pbar6.Web.Scripts;

public static class ScriptEndpoints
{
    public static void MapScripts(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/scripts", (ScriptLibrary scripts) => scripts.ReadAll());
        routes.MapGet("/api/scripts/{name}/files", (string name, ScriptLibrary scripts) => scripts.ReadFiles(name));
        routes.MapPut("/api/scripts/{name}/files/{file}", (string name, string file, SavedText text, ScriptLibrary scripts, WebSettings settings) => settings.IsDeployed
            ? throw new UserDecisionNeededException("A change of a script needs a merge request.")
            : scripts.Save(name, file, text.Content, text.Version));
        routes.MapPost("/api/drafts", (DraftRequest request, HttpContext context, DraftWriter drafts) => drafts.Write(request, PersonName.Require(context)));
        routes.MapPost("/api/drafts/zip", (Draft draft, DraftWriter drafts) => Results.File(drafts.Pack(draft), "application/zip", $"{draft.Name}.zip"));
        routes.MapPost("/api/drafts/request", (Draft draft, HttpContext context, MergeRequestWriter requests) => requests.Open(draft, PersonName.Require(context), context.RequestAborted));
        routes.MapPost("/api/drafts/save", (Draft draft, DraftWriter drafts) => drafts.Save(draft));
    }
}
