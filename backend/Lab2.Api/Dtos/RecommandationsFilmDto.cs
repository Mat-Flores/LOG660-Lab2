namespace Lab2.Api.Dtos;

public sealed record FilmRecommandeDto(int IdFilm, string Titre, double Correlation);

public sealed record RecommandationsFilmDto(
    int IdFilm,
    decimal? CoteMoyenne,
    IReadOnlyList<FilmRecommandeDto> Recommandations,
    string Message);
