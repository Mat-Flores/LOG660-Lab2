using Lab2.Api.Dtos;
using Lab2.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace Lab2.Api.Services;

/// <summary>
/// Analyse du nombre de locations sur le schéma en étoile du labo 4
/// (FAIT_LOCATION, DIM_CLIENT, DIM_TEMPS). Un filtre null vaut « Tous ».
/// </summary>
public sealed class AnalyseService
{
    // Valeurs anglaises imposées par l'énoncé et par les CHECK de DIM_TEMPS.
    private static readonly string[] Jours =
        { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

    private static readonly string[] Mois =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    };

    private readonly AppDbContext _db;

    public AnalyseService(AppDbContext db) => _db = db;

    public async Task<AnalyseCriteresDto> GetCriteresAsync(CancellationToken ct)
    {
        await _db.Database.OpenConnectionAsync(ct);
        try
        {
            List<string> groupes = await ListeAsync(
                "SELECT DISTINCT GROUPEAGE FROM DIM_CLIENT WHERE GROUPEAGE IS NOT NULL", ct);
            List<string> provinces = await ListeAsync(
                "SELECT DISTINCT PROVINCE FROM DIM_CLIENT WHERE PROVINCE IS NOT NULL ORDER BY PROVINCE", ct);

            // « 5-9 » doit précéder « 10-14 » : tri sur la borne inférieure.
            groupes = groupes.OrderBy(BorneInferieure).ThenBy(g => g).ToList();
            return new(groupes, provinces, Jours, Mois);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    public async Task<AnalyseResultatDto> CompterAsync(
        string? groupeAge, string? province, string? jour, string? mois, CancellationToken ct)
    {
        await _db.Database.OpenConnectionAsync(ct);
        try
        {
            using var cmd = NewCommand(@"
                SELECT NVL(SUM(f.NBLOCATIONS), 0)
                FROM FAIT_LOCATION f
                JOIN DIM_CLIENT c ON c.IDCLIENT = f.IDCLIENT
                JOIN DIM_TEMPS t ON t.IDTEMPS = f.IDTEMPS
                WHERE (:groupeAge IS NULL OR c.GROUPEAGE = :groupeAge)
                  AND (:province IS NULL OR UPPER(c.PROVINCE) = UPPER(:province))
                  AND (:jour IS NULL OR UPPER(TRIM(t.JOURSEMAINE)) = UPPER(:jour))
                  AND (:mois IS NULL OR UPPER(TRIM(t.MOIS)) = UPPER(:mois))");
            AddParam(cmd, "groupeAge", groupeAge);
            AddParam(cmd, "province", province);
            AddParam(cmd, "jour", jour);
            AddParam(cmd, "mois", mois);

            long total = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
            return new(groupeAge, province, jour, mois, total);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    private async Task<List<string>> ListeAsync(string sql, CancellationToken ct)
    {
        using var cmd = NewCommand(sql);
        var valeurs = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            valeurs.Add(reader.GetString(0));
        return valeurs;
    }

    private static int BorneInferieure(string groupe)
    {
        string debut = new(groupe.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(debut, out int borne) ? borne : int.MaxValue;
    }

    private OracleCommand NewCommand(string sql)
    {
        var cmd = (OracleCommand)_db.Database.GetDbConnection().CreateCommand();
        cmd.BindByName = true; // Chaque paramètre apparaît deux fois dans la requête.
        cmd.CommandText = sql;
        return cmd;
    }

    private static void AddParam(OracleCommand cmd, string name, string? value)
    {
        cmd.Parameters.Add(name, OracleDbType.Varchar2).Value =
            (object?)value ?? DBNull.Value;
    }
}
