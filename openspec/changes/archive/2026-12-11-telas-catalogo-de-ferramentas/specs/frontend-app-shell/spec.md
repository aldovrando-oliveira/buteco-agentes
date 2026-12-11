## ADDED Requirements

### Requirement: Item Ferramentas na navegação principal
A navegação principal da barra lateral SHALL ter o item "Ferramentas" (`/http-tools`), logo depois de "Servidores MCP" e antes de "Conhecimento", para os três papéis e para o papel desconhecido. O item SHALL seguir o requisito "Navegação com ícone e estado ativo por grupo de rotas", com o ícone de chave inglesa (`Wrench`) da biblioteca de ícones, decorativo, e SHALL ficar ativo em toda rota sob `/http-tools`, inclusive detalhe, cadastro e edição.

#### Scenario: Ferramentas depois de Servidores MCP
- **WHEN** a sessão de um Leitor visualiza a barra lateral
- **THEN** o link "Ferramentas" aponta para `/http-tools` e aparece entre "Servidores MCP" e "Conhecimento"

#### Scenario: Ferramentas ativo na edição
- **WHEN** a sessão de um Operador está em `/http-tools/f1/edit`
- **THEN** o item "Ferramentas" aparece ativo, e "Servidores MCP" não

## MODIFIED Requirements

### Requirement: Item Modelos na navegação principal, só para o Admin
Para a sessão de papel Admin (`panel-roles`), a navegação principal da barra lateral SHALL ter o item "Modelos" (`/models`) logo depois de "Agentes" e antes de "Servidores MCP", fora da seção "Acesso". Para o Operador, o Leitor e o papel desconhecido, a navegação SHALL NOT ter o item, e os outros itens da navegação principal SHALL continuar na mesma ordem.

O item SHALL seguir o requisito "Navegação com ícone e estado ativo por grupo de rotas", com o ícone de camadas (`Layers`) da biblioteca de ícones, decorativo.

#### Scenario: Modelos abaixo de Agentes para o Admin
- **WHEN** a sessão de um Admin visualiza a barra lateral
- **THEN** a navegação principal traz, em ordem, "Inventário", "Agentes", "Modelos", "Servidores MCP", "Ferramentas", "Conhecimento", "Canais" e "Insights", e o link "Modelos" aponta para `/models`

#### Scenario: Operador e Leitor sem o item Modelos
- **WHEN** a sessão de um Operador, e depois a de um Leitor e a de papel desconhecido, visualiza a barra lateral
- **THEN** não há link com o nome "Modelos", e a navegação principal traz "Inventário", "Agentes", "Servidores MCP", "Ferramentas", "Conhecimento", "Canais" e "Insights", nesta ordem

#### Scenario: Modelos ativo na página de Modelos
- **WHEN** a sessão de um Admin está em `/models`
- **THEN** o item "Modelos" aparece ativo, e "Agentes" não
