using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RevEx.Application.ContentSets;
using RevEx.Domain.Contracts.ContentSet;

namespace RevEx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/content-sets")]
public sealed class ContentSetsController(ContentSetsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<ContentSetDto>>> GetAll(CancellationToken token)
    {
        var result = await service.GetAll(token);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ContentSetDto>> GetById(int id, CancellationToken token)
    {
        var result = await service.GetById(id, token);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ContentSetDto>> Create(SaveContentSetDto request, CancellationToken token)
    {
        var result = await service.Create(request, token);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveContentSetDto request, CancellationToken token)
    {
        await service.Update(id, request, token);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken token)
    {
        await service.Delete(id, token);
        return NoContent();
    }

    [HttpGet("{id:int}/contents")]
    public async Task<ActionResult<IReadOnlyCollection<ContentSetContentDto>>> GetContents(int id, CancellationToken token)
    {
        var result = await service.GetContents(id, token);
        return Ok(result);
    }

    [HttpPut("{id:int}/contents/{contentId:int}")]
    public async Task<IActionResult> AddContent(int id, int contentId, CancellationToken token)
    {
        await service.AddContent(id, contentId, token);
        return NoContent();
    }

    [HttpDelete("{id:int}/contents/{contentId:int}")]
    public async Task<IActionResult> RemoveContent(int id, int contentId, CancellationToken token)
    {
        await service.RemoveContent(id, contentId, token);
        return NoContent();
    }
}
