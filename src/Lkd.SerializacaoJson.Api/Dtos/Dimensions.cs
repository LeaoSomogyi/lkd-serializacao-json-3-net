namespace Lkd.SerializacaoJson.Api.Dtos;

/// <summary>Objeto aninhado do showcase (<c>double</c>: 44.5, 3.8, 13.2 saem exatamente assim).</summary>
public sealed record Dimensions(double WidthCm, double HeightCm, double DepthCm);
