using Lab2.Api.Dtos;
using Lab2.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Oracle.ManagedDataAccess.Client;

namespace Lab2.Api.Controllers;

[ApiController]
[Route("api/analyse")]
public sealed class AnalyseController : ControllerBase
{
    private readonly AnalyseService _service;

    public AnalyseController(AnalyseService service) => _service = service;

    // GET /api/analyse/criteres
    [HttpGet("criteres")]
    public Task<ActionResult<AnalyseCriteresDto>> Criteres(CancellationToken ct) =>
        Executer(async () => await _service.GetCriteresAsync(ct));

    // GET /api/analyse/locations?groupeAge=25-29&province=QC&jour=Monday&mois=April
    // Un paramètre absent, vide ou égal à « Tous » ne filtre pas.
    [HttpGet("locations")]
    public Task<ActionResult<AnalyseResultatDto>> Locations(
        [FromQuery] string? groupeAge, [FromQuery] string? province,
        [FromQuery] string? jour, [FromQuery] string? mois, CancellationToken ct) =>
        Executer(async () => await _service.CompterAsync(
            Filtre(groupeAge), Filtre(province), Filtre(jour), Filtre(mois), ct));

    private static string? Filtre(string? valeur) =>
        string.IsNullOrWhiteSpace(valeur) ||
        valeur.Trim().Equals("Tous", StringComparison.OrdinalIgnoreCase)
            ? null
            : valeur.Trim();

    private async Task<ActionResult<T>> Executer<T>(Func<Task<T>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (OracleException ex) when (ex.Number is 942 or 904)
        {
            // Le schéma en étoile (personne 1) n'est pas encore créé dans ce compte.
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Schéma en étoile indisponible",
                detail: "Les tables FAIT_LOCATION, DIM_CLIENT et DIM_TEMPS sont introuvables.");
        }
    }
}
