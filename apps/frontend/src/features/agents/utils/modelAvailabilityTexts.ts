// Os textos do agente com modelo retirado, do quadro `AgenteModeloRetirado.dc.html` (canvas
// `H7dPBZafiSkdKd1hqesPZ6`, versão `1795578020-1055`, sha256 `ac0e546b…72`; design.md da change
// telas-curadoria-modelos, D6). Afirmação de tela sobre o `apps/api` (convenção 13, a régua do
// momento): "recusa novas tarefas" é o `ModelNotEnabled` do `EnqueueingAgentHandler.cs:72`, que
// vale enquanto o `SendMessage` conferir o par na lista curada (D7 da #296).

export const MODEL_NOT_ENABLED_BADGE = 'Modelo não habilitado';
export const MODEL_NOT_ENABLED_DETAIL =
  'O modelo deste agente não está mais habilitado para o provedor. Ele recusa novas tarefas até um modelo habilitado ser escolhido em Editar.';
export const MODEL_NOT_ENABLED_FORM =
  'O modelo atual deste agente foi retirado da lista de habilitados. Escolha um modelo habilitado para salvar; enquanto isso, o agente recusa novas tarefas.';
