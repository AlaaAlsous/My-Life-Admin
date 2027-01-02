using System.Security.Claims;
using My_Life_Admin.DTOs.Prices;
using My_Life_Admin.Models;
using My_Life_Admin.Prices;
using My_Life_Admin.Services;

namespace My_Life_Admin.Endpoints;

public static class PriceWatchEndpoints
{
    public static IEndpointRouteBuilder MapPriceWatchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/prices");

        group.MapGet("/", GetAllAsync);
        group.MapPost("/", AddAsync).RequireRateLimiting(AuthRateLimiting.PagePolicyName);
        group.MapPost("/{id:int}/check", CheckAsync).RequireRateLimiting(AuthRateLimiting.PagePolicyName);
        group.MapDelete("/{id:int}", DeleteAsync);

        return app;
    }

    public static async Task<IResult> GetAllAsync(ClaimsPrincipal user, IPriceWatchService service)
    {
        if (user.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok((await service.GetByUserIdAsync(userId)).Select(ToDto));
    }

    public static async Task<IResult> AddAsync(
        AddPriceWatchDto dto,
        ClaimsPrincipal user,
        IPriceWatchService service,
        CancellationToken cancellationToken)
    {
        if (user.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            var watch = await service.AddAsync(userId, dto.Url, cancellationToken);
            return TypedResults.Created($"/api/prices/{watch.Id}", ToDto(watch));
        }
        catch (Exception ex) when (ex is ArgumentException or PriceReadException)
        {
            return TypedResults.BadRequest(new ErrorResponse(ex.Message));
        }
    }

    public static async Task<IResult> CheckAsync(
        int id,
        ClaimsPrincipal user,
        IPriceWatchService service,
        CancellationToken cancellationToken)
    {
        if (user.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        return await service.CheckAsync(id, userId, cancellationToken) is { } watch
            ? TypedResults.Ok(ToDto(watch))
            : TypedResults.NotFound();
    }

    public static async Task<IResult> DeleteAsync(int id, ClaimsPrincipal user, IPriceWatchService service)
    {
        if (user.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        await service.DeleteAsync(id, userId);
        return TypedResults.NoContent();
    }

    private static PriceWatchDto ToDto(PriceWatch watch) => new()
    {
        Id = watch.Id,
        Url = watch.Url,
        Title = watch.Title,
        Price = watch.Price,
        Currency = watch.Currency,
        PreviousPrice = watch.PreviousPrice,
        PriceChangedAt = watch.PriceChangedAt,
        CheckedAt = watch.CheckedAt,
        LastError = watch.LastError
    };
}
