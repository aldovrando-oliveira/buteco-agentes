## ADDED Requirements

### Requirement: Asserção de relógio real tem folga medida
Toda asserção sobre tempo decorrido em relógio real e todo prazo de espera de um teste SHALL ter folga medida. Isso
cobre o prazo escrito no caso e também o prazo que vale para a suíte inteira, como o `testTimeout` e o
`asyncUtilTimeout` do `apps/frontend`.

- **A folga:** o limite SHALL ter folga de pelo menos 5× sobre o maior tempo medido do trecho, com a CPU mais baixa
  observada nas saídas guardadas.
- **Quando o intervalo soma um prazo do sistema sob teste:** a folga SHALL ser contada sobre o excesso acima desse
  prazo.
- **A medida:** o trecho medido SHALL imprimir a própria duração numa linha `[prazo]`.
- **O defeito que a asserção protege:** SHALL continuar reprovando o caso dentro do limite, provado pelo
  `scripts/medicao/guarda.py` com 3 de 3 rodadas.
- **Mudar um limite:** só com a medida registrada, e nunca só para o caso passar.

#### Scenario: Teto com folga medida acima do piso
- **WHEN** o início do login federado espera um provedor que não responde, com o prazo explícito de 10 s, e a CPU está
  estrangulada
- **THEN** o caso aprova, porque o teto tem margem de pelo menos 5× o maior excesso medido sobre os 10 s

#### Scenario: Sem o prazo explícito, o caso reprova dentro do teto
- **WHEN** o prazo explícito do início é removido, e o `HttpClient` cai no padrão de 100 s
- **THEN** o caso reprova pelo teto, em 3 de 3 rodadas

#### Scenario: Relógio falso avança só depois do timer registrado
- **WHEN** a volta da chamada ao gerenciador de chaves demora em tempo real, e o serviço registra o timer seguinte
  depois disso
- **THEN** o teste espera o timer antes de avançar o relógio falso, e o caso aprova sem afrouxar a asserção de que
  nenhuma chamada sai antes da hora

#### Scenario: Prazo de suíte sai de medida
- **WHEN** o `testTimeout` do `apps/frontend` é fixado
- **THEN** o valor vem do maior caso medido, com a CPU mais baixa observada, com folga de pelo menos 5×, e o
  levantamento registra a medida
