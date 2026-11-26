// <copyright file="RedirectsController.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using AutoMapper;
using LeadCMS.Data;
using LeadCMS.DTOs;
using LeadCMS.Entities;
using LeadCMS.Exceptions;
using LeadCMS.Helpers;
using LeadCMS.Infrastructure;
using LeadCMS.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeadCMS.Controllers;

[Authorize(Roles = "Admin")]
[Route("api/[controller]")]
public class RedirectsController : BaseController<Redirect, RedirectCreateDto, RedirectUpdateDto, RedirectDetailsDto>
{
    private readonly IRedirectService redirectService;

    public RedirectsController(
        PgDbContext dbContext,
        IMapper mapper,
        EsDbContext esDbContext,
        QueryProviderFactory<Redirect> queryProviderFactory,
        ISyncService syncService,
        IRedirectService redirectService)
        : base(dbContext, mapper, esDbContext, queryProviderFactory, syncService)
    {
        this.redirectService = redirectService;
    }

    /// <summary>
    /// Creates a new redirect after validating uniqueness and cycle constraints.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public override async Task<ActionResult<RedirectDetailsDto>> Post([FromBody] RedirectCreateDto value)
    {
        await redirectService.ValidateAsync(value);
        return await base.Post(value);
    }

    /// <summary>
    /// Updates a redirect after validating uniqueness and cycle constraints.
    /// </summary>
    [HttpPatch("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public override async Task<ActionResult<RedirectDetailsDto>> Patch(int id, [FromBody] RedirectUpdateDto value)
    {
        var existing = await FindOrThrowNotFound(id);

        if (existing.IsAutoDiscovered && HasFromOrToChange(value))
        {
            throw new UnprocessableEntityException(
                "Auto-discovered redirects are read-only except for the Kind field. " +
                "Delete the redirect to suppress it permanently.");
        }

        // Build post-patch state for validation by mapping the existing entity to a CreateDto,
        // then overlaying the incoming update fields (NullProperties handling is automatic via WithPatchDtoSupport).
        var merged = mapper.Map<RedirectCreateDto>(existing);
        mapper.Map(value, merged);

        await redirectService.ValidateAsync(merged, excludeId: id);
        return await Patch(existing, value);
    }

    /// <summary>
    /// Deletes a redirect. For auto-discovered redirects the entry is suppressed rather than
    /// physically deleted so that discovery does not recreate it on the next run.
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public override async Task<ActionResult> Delete(int id)
    {
        var entity = await FindOrThrowNotFound(id);

        var suppressed = SuppressOrRemove(new List<Redirect> { entity });
        await dbContext.SaveChangesAsync();
        await RecordSuppressedAsDeletedAsync(suppressed);

        return NoContent();
    }

    /// <summary>
    /// Deletes several redirects at once. Auto-discovered redirects are suppressed rather than
    /// physically deleted, exactly as in <see cref="Delete(int)"/>, so that discovery does not
    /// recreate them on the next run.
    /// </summary>
    [HttpDelete("bulk")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public override async Task<ActionResult> DeleteMany([FromBody] List<int> ids)
    {
        var suppressed = new List<Redirect>();

        return await BulkDeleteHelper.ExecuteAsync(
            dbContext,
            dbSet,
            ids,
            customDelete: entities => suppressed.AddRange(SuppressOrRemove(entities)),
            onAfterDelete: _ => RecordSuppressedAsDeletedAsync(suppressed));
    }

    /// <summary>
    /// Discovers redirects from Content change history, persists new ones to the database,
    /// and returns the stored redirects filtered and paged using the same query parameters
    /// as <c>GET /api/redirects</c>. Already manually created or edited redirects are not
    /// overwritten. Previously suppressed sources are not re-discovered.
    /// </summary>
    [HttpPost("discover")]
    [ProducesResponseType(typeof(List<RedirectDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<List<RedirectDetailsDto>>> Discover([FromQuery] string? query)
    {
        await redirectService.DiscoverAsync();
        return await Get(query);
    }

    private static bool HasFromOrToChange(RedirectUpdateDto value)
    {
        var restrictedFields = new[]
        {
            nameof(RedirectUpdateDto.SourceType),
            nameof(RedirectUpdateDto.FromPath),
            nameof(RedirectUpdateDto.FromLanguage),
            nameof(RedirectUpdateDto.FromSlug),
            nameof(RedirectUpdateDto.FromContentId),
            nameof(RedirectUpdateDto.TargetType),
            nameof(RedirectUpdateDto.ToUrl),
            nameof(RedirectUpdateDto.ToPath),
            nameof(RedirectUpdateDto.ToLanguage),
            nameof(RedirectUpdateDto.ToSlug),
            nameof(RedirectUpdateDto.ToContentId),
        };

        return value.SourceType != null
            || value.FromPath != null
            || value.FromLanguage != null
            || value.FromSlug != null
            || value.FromContentId != null
            || value.TargetType != null
            || value.ToUrl != null
            || value.ToPath != null
            || value.ToLanguage != null
            || value.ToSlug != null
            || value.ToContentId != null
            || Array.Exists(restrictedFields, f => value.NullProperties.Contains(f));
    }

    /// <summary>
    /// Marks auto-discovered redirects as suppressed and removes all others. Suppressed rows
    /// stay in the table as tombstones: discovery skips any source with a suppressed row, and
    /// the global query filter on IsAutoDiscoverySuppressed hides them from normal queries.
    /// A physical delete would leave no trace, and the next discovery run would recreate them.
    /// </summary>
    /// <returns>The redirects that were suppressed rather than removed.</returns>
    private List<Redirect> SuppressOrRemove(List<Redirect> entities)
    {
        var suppressed = new List<Redirect>();

        foreach (var entity in entities)
        {
            if (entity.IsAutoDiscovered)
            {
                entity.IsAutoDiscoverySuppressed = true;
                suppressed.Add(entity);
            }
            else
            {
                dbContext.Remove(entity);
            }
        }

        return suppressed;
    }

    /// <summary>
    /// Records a Deleted ChangeLog entry for each suppressed redirect so that sync clients see
    /// it as deleted. The automatic ChangeLog written when the suppression flag was saved is a
    /// Modified entry, which the sync query does not report.
    /// </summary>
    private async Task RecordSuppressedAsDeletedAsync(List<Redirect> suppressed)
    {
        if (suppressed.Count == 0)
        {
            return;
        }

        foreach (var entity in suppressed)
        {
            dbContext.ChangeLogs!.Add(new ChangeLog
            {
                ObjectType = nameof(Redirect),
                EntityState = EntityState.Deleted,
                CreatedAt = DateTime.UtcNow,
                ObjectId = entity.Id,
                Data = JsonHelper.Serialize(entity),
            });
        }

        await dbContext.SaveChangesAsync();
    }
}

