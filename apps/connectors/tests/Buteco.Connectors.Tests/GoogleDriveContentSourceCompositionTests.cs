using System.Net;
using Buteco.Connectors.Connectors;
using Buteco.Connectors.Connectors.GoogleDrive;
using Buteco.Connectors.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Connectors.Tests;

/// <summary>
/// O caminho que só a antiga <c>ManualGoogleDriveTests</c> percorria, agora sem rede (change ignorados-fora-do-skip,
/// #384, D6): o <see cref="IFolderContentSource"/> keyed <c>google-drive</c> composto pelo
/// <c>AddGoogleDriveConnector</c> do host real, sobre o <see cref="GoogleDriveFakeHandler"/>. A
/// <see cref="GoogleDriveFolderContentSourceTests"/> cobre o mesmo comportamento com o conector montado à mão; aqui o
/// que se afirma é a composição pelo registro. A conferência contra o Drive real é o roteiro "Conferência no Drive
/// real" do <c>docs/development.md</c>.
/// </summary>
public class GoogleDriveContentSourceCompositionTests
{
    [Fact]
    public async Task ContentSourceDoRegistro_ListaARaizEEntregaOMarkdownExportadoEBaixado()
    {
        var key = TestServiceAccountKey.Create();
        await using var factory = new ConnectorsFactory(withFakeConnector: false, googleKeyBase64: key.Base64);
        factory.Google.OnPath(GoogleDriveTestKit.FolderPath, _ => GoogleDriveFakeHandler.Fixture("pasta-principal.json"));
        factory.Google.OnList("'pasta-principal' in parents", _ => GoogleDriveFakeHandler.Fixture("raiz-p3.json"));
        factory.Google.OnPath("/drive/v3/files/arquivo-doc-tabela/export", _ => GoogleDriveFakeHandler.Fixture("export-doc-tabela-e-listas.md"));
        factory.Google.OnPath("/drive/v3/files/arquivo-md-01", _ => GoogleDriveFakeHandler.Fixture("download-md.md"));
        var source = ContentSource(factory);

        var listing = await source.ListRootAsync("pasta-principal", CancellationToken.None);
        var exported = await source.GetMarkdownAsync(listing.Files.Single(file => file.ExternalRef == "arquivo-doc-tabela"), CancellationToken.None);
        var downloaded = await source.GetMarkdownAsync(listing.Files.Single(file => file.ExternalRef == "arquivo-md-01"), CancellationToken.None);

        Assert.Equal(
            ["arquivo-doc-outro-dono", "arquivo-doc-longo", "arquivo-doc-tabela", "arquivo-doc-imagem", "arquivo-md-01", "arquivo-md-02"],
            listing.Files.Select(file => file.ExternalRef).ToList());
        Assert.Equal(
            ["shortcut-not-followed", "unsupported-type", "subfolder-not-synced", "download-blocked"],
            listing.Ignored.Select(ignored => ignored.Code).ToList());
        Assert.Equal(GoogleDriveFolderContentSourceTests.ReadFixture("export-doc-tabela-e-listas.md"), exported);
        Assert.Equal(GoogleDriveFolderContentSourceTests.ReadFixture("download-md.md"), downloaded);
        Assert.Contains(factory.Google.DriveRequests, request => request.Uri.AbsolutePath == "/drive/v3/files/arquivo-md-01" && request.Query("alt") == "media");
    }

    [Fact]
    public async Task ContentSourceDoRegistro_PastaSemAcesso_AccessDeniedComOEmailDaConta()
    {
        var key = TestServiceAccountKey.Create();
        await using var factory = new ConnectorsFactory(withFakeConnector: false, googleKeyBase64: key.Base64);
        factory.Google.OnPath(GoogleDriveTestKit.FolderPath, _ => GoogleDriveTestKit.NotFound("pasta-principal"));
        factory.Google.OnList("'pasta-principal' in parents", _ => GoogleDriveFakeHandler.Json(HttpStatusCode.OK, """{"files":[]}"""));
        var source = ContentSource(factory);

        var failure = await Assert.ThrowsAsync<ConnectorFailure>(() => source.ListRootAsync("pasta-principal", CancellationToken.None));

        Assert.Equal("access-denied", failure.Code);
        Assert.Equal(TestServiceAccountKey.ClientEmail, failure.Detail);
    }

    private static IFolderContentSource ContentSource(ConnectorsFactory factory)
    {
        _ = factory.CreateClient();
        return factory.Services.GetRequiredKeyedService<IFolderContentSource>(GoogleDriveRegistrationExtensions.ProviderKey);
    }
}
