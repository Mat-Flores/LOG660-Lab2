namespace Lab2.Api.Dtos;

// Valeurs proposées pour les quatre filtres de l'analyse (labo 4, tâche 1.3).
public sealed record AnalyseCriteresDto(
    IReadOnlyList<string> GroupesAge,
    IReadOnlyList<string> Provinces,
    IReadOnlyList<string> Jours,
    IReadOnlyList<string> Mois);

// Filtres effectivement appliqués (null = Tous) et nombre de locations obtenu.
public sealed record AnalyseResultatDto(
    string? GroupeAge,
    string? Province,
    string? Jour,
    string? Mois,
    long NbLocations);
