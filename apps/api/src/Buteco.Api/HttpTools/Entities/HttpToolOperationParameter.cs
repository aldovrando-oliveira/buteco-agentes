using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Entities;

/// <summary>
/// Um parâmetro da operação, como é gravado no jsonb <c>Parameters</c> (change operacoes-de-ferramenta,
/// D5 e D6). Os enums vão pelo nome do membro. <see cref="FixedValue"/> só no fixo não secreto;
/// <see cref="EncryptedFixedValue"/> só no fixo secreto, cifrado com a chave da credencial da Ferramenta.
/// O apps/workers vai ler este formato na #345.
/// </summary>
public sealed record HttpToolOperationParameter(
    string Name,
    HttpToolParameterLocation Location,
    HttpToolParameterType Type,
    HttpToolParameterSource Source,
    bool Required,
    string? Description,
    string? FixedValue,
    bool Secret,
    string? EncryptedFixedValue)
{
    public bool IsFixedSecret => Source == HttpToolParameterSource.Fixed && Secret;

    public HttpToolParameterShape ToShape() => new(Name, Location, Type, Source, Required, Description);
}
