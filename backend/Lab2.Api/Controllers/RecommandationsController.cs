using Lab2.Api.Dtos;
using Lab2.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Oracle.ManagedDataAccess.Client;

namespace Lab2.Api.Controllers;

[ApiController]
[Route("api/films/{idFilm:int}/recommandations")]
public sealed class RecommandationsController : ControllerBase
{
    private readonly RecommandationService _service;

    public RecommandationsController(RecommandationService service) => _service = service;

    // GET /api/films/123/recommandations?idUtilisateur=456
    [HttpGet]
    public async Task<ActionResult<RecommandationsFilmDto>> Get(
        int idFilm, [FromQuery] int idUtilisateur, CancellationToken ct)
    {
        if (idFilm <= 0 || idUtilisateur <= 0)
            return BadRequest("Les identifiants du film et du client doivent être positifs.");

        try
        {
            return Ok(await _service.GetAsync(idFilm, idUtilisateur, ct));
        }
        catch (OracleException ex) when (ex.Number is 942 or 904 or 4063)
        {
            // Les deux vues de la personne 4 ou le mapping n'existent pas encore.
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Fonctionnalité en attente de configuration",
                detail: "Le schéma de recommandations Oracle n'est pas encore disponible. " +
                        "Voir les scripts SQL/ et le travail de la personne 4.");
        }
    }
}
