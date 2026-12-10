namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 — marcadores das "views" (recortes) do mesmo DTO, como no <c>Views.java</c> do repo irmão.
/// <see cref="Detail"/> herda de <see cref="Summary"/>: quem está na view Summary também aparece na Detail.
/// </summary>
/// <remarks>Classes abstratas vazias: só servem como TIPO (nunca são instanciadas).</remarks>
public static class Views
{
    public abstract class Summary
    {
    }

    public abstract class Detail : Summary
    {
    }
}
