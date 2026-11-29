using Lab2.Api.Dtos;
using Lab2.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace Lab2.Api.Services;

/// <summary>
/// Lit les vues locales de la personne 4. Ne calcule pas CORR en direct.
/// L4_FILM_MAPPING relie explicitement les identifiants externes et locaux.
/// </summary>
public sealed class RecommandationService
{
    private readonly AppDbContext _db;

    public RecommandationService(AppDbContext db) => _db = db;

    public async Task<RecommandationsFilmDto> GetAsync(
        int idFilm, int idUtilisateur, CancellationToken ct)
    {
        await _db.Database.OpenConnectionAsync(ct);
        try
        {
            // Si le film ne possède pas de correspondance validée, ne pas en inventer une.
            int? idExterne = await GetFilmExterneAsync(idFilm, ct);
            if (idExterne is null)
                return new(idFilm, null, Array.Empty<FilmRecommandeDto>(),
                    "Film non associé aux évaluations externes. Aucune recommandation fiable disponible.");

            decimal? cote = await GetCoteAsync(idExterne.Value, ct);
            IReadOnlyList<FilmRecommandeDto> films =
                await GetTopTroisAsync(idFilm, idUtilisateur, ct);

            string message = films.Count == 0
                ? "Aucune recommandation admissible (corrélation positive, historique ou correspondance absente)."
                : "Recommandations basées sur les évaluations communes de la source externe.";
            return new(idFilm, cote, films, message);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    private async Task<int?> GetFilmExterneAsync(int idFilm, CancellationToken ct)
    {
        using var cmd = NewCommand(@"
            SELECT IDFILMEXTERNE FROM L4_FILM_MAPPING
            WHERE IDFILMLOCAL = :idFilm");
        AddParam(cmd, "idFilm", idFilm);
        object? result = await cmd.ExecuteScalarAsync(ct);
        return result is null || result is DBNull ? null : Convert.ToInt32(result);
    }

    private async Task<decimal?> GetCoteAsync(int idExterne, CancellationToken ct)
    {
        using var cmd = NewCommand(@"
            SELECT ROUND(COTEMOYENNE, 2) FROM L4_V_MOYENNE_API
            WHERE IDFILMEXTERNE = :idExterne");
        AddParam(cmd, "idExterne", idExterne);
        object? result = await cmd.ExecuteScalarAsync(ct);
        return result is null || result is DBNull ? null : Convert.ToDecimal(result);
    }

    private async Task<IReadOnlyList<FilmRecommandeDto>> GetTopTroisAsync(
        int idFilm, int idUtilisateur, CancellationToken ct)
    {
        using var cmd = NewCommand(@"
            SELECT f.IDFILM, f.TITRE, c.INDICECORRELATION
            FROM L4_FILM_MAPPING baseFilm
            JOIN L4_V_CORRELATIONS_API c
              ON (c.IDFILMEXTERNE1 = baseFilm.IDFILMEXTERNE
               OR c.IDFILMEXTERNE2 = baseFilm.IDFILMEXTERNE)
            JOIN L4_FILM_MAPPING correspondant
              ON correspondant.IDFILMEXTERNE = CASE
                   WHEN c.IDFILMEXTERNE1 = baseFilm.IDFILMEXTERNE
                     THEN c.IDFILMEXTERNE2
                   ELSE c.IDFILMEXTERNE1
                 END
            JOIN FILM f ON f.IDFILM = correspondant.IDFILMLOCAL
            WHERE baseFilm.IDFILMLOCAL = :film
              AND correspondant.IDFILMLOCAL <> :film
              AND c.INDICECORRELATION > 0
              AND NOT EXISTS (
                  SELECT 1 FROM LOCATION l
                  JOIN COPIE cp ON cp.CODECOPIE = l.CODECOPIE
                  WHERE l.IDUTILISATEUR = :client
                    AND cp.IDFILM = correspondant.IDFILMLOCAL
              )
              AND NOT EXISTS (
                  SELECT 1 FROM FAIT_LOCATION fl
                  JOIN DIM_CLIENT dc ON dc.IDCLIENT = fl.IDCLIENT
                  JOIN DIM_FILM df ON df.IDFILM = fl.IDFILM
                  WHERE dc.IDUTILISATEURSOURCE = :client
                    AND df.IDFILMSOURCE = correspondant.IDFILMLOCAL
              )
            ORDER BY c.INDICECORRELATION DESC, f.TITRE, f.IDFILM
            FETCH FIRST 3 ROWS ONLY");
        AddParam(cmd, "film", idFilm);
        AddParam(cmd, "client", idUtilisateur);

        var results = new List<FilmRecommandeDto>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            results.Add(new(
                Convert.ToInt32(reader.GetValue(0)),
                reader.GetString(1),
                reader.GetDouble(2)));
        }
        return results;
    }

    private OracleCommand NewCommand(string sql)
    {
        var connection = _db.Database.GetDbConnection();
        var cmd = (OracleCommand)connection.CreateCommand();
        cmd.BindByName = true; // Le même paramètre :film/:client peut apparaître plusieurs fois.
        cmd.CommandText = sql;
        return cmd;
    }

    private static void AddParam(OracleCommand cmd, string name, int value)
    {
        cmd.Parameters.Add(name, OracleDbType.Int32).Value = value;
    }
}
