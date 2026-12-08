using Buteco.Api.AgentHttpToolBindings;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Buteco.Api.Tests.AgentHttpToolBindings;

/// <summary>A colisão de nome do conjunto e o reconhecimento da violação do índice (change vinculo-agente-operacao, D5).</summary>
public class HttpToolFunctionNameCollisionsTests
{
    private static readonly Guid ToolA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid ToolB = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid ToolC = Guid.Parse("00000000-0000-0000-0000-00000000000c");

    private static HttpToolFunctionEntry Entry(string functionName, Guid toolId, string toolName) =>
        new(Guid.NewGuid(), functionName, toolId, toolName);

    [Fact]
    public void SameNameInTwoTools_Collides()
    {
        var collision = Assert.Single(HttpToolFunctionNameCollisions.Find([
            Entry("criar_pedido", ToolA, "API de Pedidos"),
            Entry("criar_pedido", ToolB, "API Legado"),
            Entry("listar_pedidos", ToolA, "API de Pedidos"),
        ]));

        Assert.Equal("criar_pedido", collision.FunctionName);
        Assert.Equal([(ToolB, "API Legado"), (ToolA, "API de Pedidos")], collision.HttpTools);
    }

    [Fact]
    public void DifferentNames_DoNotCollide() =>
        Assert.Empty(HttpToolFunctionNameCollisions.Find([Entry("criar_pedido", ToolA, "A"), Entry("cancelar_pedido", ToolB, "B")]));

    [Fact]
    public void NamesDifferingOnlyInCase_DoNotCollide() =>
        Assert.Empty(HttpToolFunctionNameCollisions.Find([Entry("criar_pedido", ToolA, "A"), Entry("Criar_pedido", ToolB, "B")]));

    [Fact]
    public void SameTool_IsNotACollision() =>
        Assert.Empty(HttpToolFunctionNameCollisions.Find([Entry("criar_pedido", ToolA, "A"), Entry("criar_pedido", ToolA, "A")]));

    [Fact]
    public void ThreeTools_OneCollisionWithThree_AndTwoNamesComeInOrdinalOrder()
    {
        var collisions = HttpToolFunctionNameCollisions.Find([
            Entry("z_nome", ToolA, "A"), Entry("z_nome", ToolB, "B"),
            Entry("a_nome", ToolA, "A"), Entry("a_nome", ToolB, "B"), Entry("a_nome", ToolC, "C"),
        ]);

        Assert.Equal(["a_nome", "z_nome"], collisions.Select(collision => collision.FunctionName));
        Assert.Equal(3, collisions[0].HttpTools.Count);
    }

    [Fact]
    public void BindingMessage_NamesTheFunctionAndTheTools()
    {
        var message = HttpToolFunctionNameCollisions.BindingMessage(new HttpToolFunctionNameCollision("criar_pedido", [(ToolA, "API de Pedidos"), (ToolB, "API Legado")]));

        Assert.Equal(
            $"A função criar_pedido aparece em mais de uma Ferramenta deste conjunto: API de Pedidos ({ToolA}), API Legado ({ToolB}). Um agente não pode receber duas funções com o mesmo nome.",
            message);
    }

    [Fact]
    public void RenameMessage_ListsTheAgentsWithTheirTool()
    {
        var message = HttpToolFunctionNameCollisions.RenameMessage("criar_pedido", [
            new HttpToolRenameCollision(Guid.NewGuid(), "Atendente Delivery", ToolB, "API Legado"),
            new HttpToolRenameCollision(Guid.NewGuid(), "Reservas", ToolB, "API Legado"),
        ]);

        Assert.Equal(
            "O nome criar_pedido já é de uma função de outra Ferramenta em agentes que usam esta operação: Atendente Delivery (API Legado), Reservas (API Legado).",
            message);
    }

    [Fact]
    public void IsViolation_OnlyForTheBindingIndex_DirectOrWrapped()
    {
        var ours = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: HttpToolFunctionNameCollisions.IndexName);
        var other = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "IX_http_tool_operations_tool_function_name");
        var foreignKey = new PostgresException("fk", "ERROR", "ERROR", PostgresErrorCodes.ForeignKeyViolation, constraintName: HttpToolFunctionNameCollisions.IndexName);

        Assert.True(HttpToolFunctionNameCollisions.IsViolation(ours));
        Assert.True(HttpToolFunctionNameCollisions.IsViolation(new DbUpdateException("save", ours)));
        Assert.False(HttpToolFunctionNameCollisions.IsViolation(other));
        Assert.False(HttpToolFunctionNameCollisions.IsViolation(new DbUpdateException("save", foreignKey)));
        Assert.False(HttpToolFunctionNameCollisions.IsViolation(new InvalidOperationException("outra")));
    }
}
