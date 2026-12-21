import type { Reporter, TestModule, Vitest } from 'vitest/node';

// O relatório dos casos mais lentos de cada rodada (#226; design.md da change frontend-casos-lentos, D4): a suíte não
// pode engordar sem ninguém ver. Lista os 10 casos mais lentos e, numa linha de AVISO, todo caso acima de 1/5 do
// `testTimeout` — a folga de 5× que fixou o prazo acabou para ele. O aviso não reprova a rodada. Toda linha sai com o
// prefixo `[lentos]`, que o `scripts/medicao/suite.sh` recorta para o `frontend-lentos.txt`.

export interface CaseDuration {
  file: string;
  name: string;
  durationMs: number;
  failed: boolean;
}

export interface SlowestCases {
  limitMs: number;
  top: CaseDuration[];
  aboveLimit: CaseDuration[];
}

export const TOP = 10;

// A escolha, sem I/O: os `TOP` mais lentos, do mais lento ao mais rápido (o empate fica na ordem do arquivo e do
// nome, para a saída não variar entre rodadas iguais), e todo caso acima de 1/5 do `testTimeout`.
export function selectSlowest(
  cases: readonly CaseDuration[],
  testTimeoutMs: number,
  top = TOP,
): SlowestCases {
  const limitMs = testTimeoutMs / 5;
  const ordered = [...cases].sort(
    (a, b) =>
      b.durationMs - a.durationMs || a.file.localeCompare(b.file) || a.name.localeCompare(b.name),
  );
  return {
    limitMs,
    top: ordered.slice(0, top),
    aboveLimit: ordered.filter((c) => c.durationMs > limitMs),
  };
}

const seconds = (ms: number) => `${(ms / 1000).toFixed(2).replace('.', ',')} s`;

function line(c: CaseDuration): string {
  return `[lentos]   ${seconds(c.durationMs).padStart(8)}  ${c.file} › ${c.name}${c.failed ? '  (reprovado)' : ''}`;
}

export function formatSlowest(result: SlowestCases, total: number): string[] {
  const out = [
    `[lentos] Casos mais lentos da rodada (${result.top.length} de ${total}; aviso acima de 1/5 do testTimeout, ${seconds(result.limitMs)})`,
    ...result.top.map(line),
  ];
  const biggest = result.top[0];
  if (result.aboveLimit.length > 0) {
    out.push(
      `[lentos] AVISO: ${result.aboveLimit.length} caso(s) acima de 1/5 do testTimeout (${seconds(result.limitMs)}): a folga de 5× do prazo acabou para eles`,
      ...result.aboveLimit.map(line),
    );
  }
  out.push(
    `[lentos] resumo: maior ${biggest ? `${seconds(biggest.durationMs)} (${biggest.file} › ${biggest.name})` : 'nenhum caso'}; ${result.aboveLimit.length} acima de 1/5 do testTimeout (${seconds(result.limitMs)})`,
  );
  return out;
}

export default class SlowestCasesReporter implements Reporter {
  private vitest!: Vitest;

  onInit(vitest: Vitest) {
    this.vitest = vitest;
  }

  onTestRunEnd(testModules: ReadonlyArray<TestModule>) {
    const root = this.vitest.config.root;
    const cases: CaseDuration[] = [];
    for (const module of testModules) {
      const file = module.moduleId.startsWith(root)
        ? module.moduleId.slice(root.length + 1)
        : module.moduleId;
      for (const test of module.children.allTests()) {
        const diagnostic = test.diagnostic();
        if (!diagnostic) continue;
        cases.push({
          file,
          name: test.fullName,
          durationMs: diagnostic.duration,
          failed: test.result().state === 'failed',
        });
      }
    }
    const result = selectSlowest(cases, this.vitest.config.testTimeout);
    for (const l of formatSlowest(result, cases.length)) this.vitest.logger.log(l);
  }
}
