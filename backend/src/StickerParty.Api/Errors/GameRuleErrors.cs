using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using StickerParty.Domain;

namespace StickerParty.Api.Errors;

public static class GameRuleStatusCodes
{
    public static int For(string code) => code switch
    {
        ErrorCodes.RoomNotFound or ErrorCodes.EntryNotFound => StatusCodes.Status404NotFound,
        ErrorCodes.NotHost => StatusCodes.Status403Forbidden,
        ErrorCodes.RoomFull or ErrorCodes.MatchInProgress or ErrorCodes.NicknameTaken or
            ErrorCodes.WrongPhase or ErrorCodes.AlreadySubmitted or ErrorCodes.AlreadyVoted or
            ErrorCodes.UsernameTaken or ErrorCodes.AlreadyHasAccount or ErrorCodes.StickerLibraryFull or
            ErrorCodes.AlreadyEntered => StatusCodes.Status409Conflict,
        ErrorCodes.AccountRequired => StatusCodes.Status403Forbidden,
        ErrorCodes.InvalidCredentials => StatusCodes.Status401Unauthorized,
        ErrorCodes.GifsUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}

/// <summary>Turns rule violations in controllers into RFC 7807 problem responses.</summary>
public sealed class GameRuleExceptionFilter(ProblemDetailsFactory problemDetailsFactory) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not GameRuleException rule)
        {
            return;
        }

        var status = GameRuleStatusCodes.For(rule.Code);
        var problem = problemDetailsFactory.CreateProblemDetails(context.HttpContext, status, title: rule.Message);
        problem.Extensions["code"] = rule.Code;

        context.Result = new ObjectResult(problem) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}

/// <summary>Sends rule violations to the SignalR caller as a readable error message.</summary>
public sealed class GameRuleHubFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        try
        {
            return await next(invocationContext);
        }
        catch (GameRuleException ex)
        {
            throw new HubException(ex.Message);
        }
    }
}
