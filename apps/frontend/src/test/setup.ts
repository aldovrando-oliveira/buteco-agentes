import { afterEach, beforeEach, vi } from 'vitest';
import { cleanup, configure } from '@testing-library/react';
import '@testing-library/jest-dom/vitest';
import { MemoryStorage, signInForTest } from './authFakes';
import { FakeLockManager } from './fakeLocks';

// O padrão de 1s das consultas assíncronas do Testing Library é curto para esta
// suíte: os formulários abrem dropdowns do Mantine, que montam em portal depois
// de uma transição, enquanto cinquenta e quatro arquivos de teste rodam em
// paralelo. Sob contenção, a opção ainda não existe quando o prazo acaba.
//
// Era a causa da instabilidade que apareceu desde a etapa da casca do painel:
// falhas em testes de formulário que somem quando rodados isolados. Não é
// lógica de teste errada — os helpers já usam consulta assíncrona —, é prazo
// padrão apertado.
//
// O valor foi conferido por medida na change frontend-casos-lentos (D3, 20/12/2026): a maior espera única com
// maxWorkers 4 foi 998 ms, com CPU mínima 27, e 5 × 998 ms cabe nos 5 s. Fica menor que o testTimeout (25 s) do
// vite.config.ts: a espera que não acha reprova com "Unable to find …" antes do prazo do caso.
configure({ asyncUtilTimeout: 5000 });

// As transições do Mantine desligadas num lugar só (design.md da change frontend-casos-lentos, D8). O `respectReducedMotion`
// com a mídia `prefers-reduced-motion: reduce` (no `matchMedia` abaixo) zera a duração da `Transition` (modal, dropdown)
// e do `Collapse`. Sem isso, o conteúdo de um `Collapse` recém-aberto fica com `display: none` até o quadro de animação
// seguinte, e com a CPU estrangulada um `getByRole` síncrono não o acha (o caso do `AgentToolsTab.httpTools`, D6). O
// tema de produção (`src/theme.ts`) não muda: o mock vale só para a suíte.
vi.mock('../theme', async (importOriginal) => {
  const original = await importOriginal<typeof import('../theme')>();
  return { ...original, theme: { ...original.theme, respectReducedMotion: true } };
});

// Com `test.globals: false`, o auto-cleanup do Testing Library (que depende
// de detectar um `afterEach` global) não é registrado sozinho — chamamos
// explicitamente para desmontar o componente renderizado após cada teste.
afterEach(() => {
  cleanup();
});

// jsdom não implementa matchMedia; o MantineProvider chama isso ao resolver
// o color scheme mesmo quando defaultColorScheme não é "auto".
if (!window.matchMedia) {
  window.matchMedia = (query: string) =>
    ({
      matches: query === '(prefers-reduced-motion: reduce)',
      media: query,
      onchange: null,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: () => {},
      removeEventListener: () => {},
      dispatchEvent: () => false,
    }) as MediaQueryList;
}

// jsdom não implementa ResizeObserver; o ScrollArea do Mantine usa isso para
// medir o conteúdo e decidir quando exibir a scrollbar.
if (!window.ResizeObserver) {
  window.ResizeObserver = class ResizeObserver {
    observe() {}
    unobserve() {}
    disconnect() {}
  };
}

// jsdom não implementa scrollIntoView; o Combobox do Mantine (usado pelo
// Select) chama isso ao abrir o dropdown para posicionar a opção ativa.
if (!Element.prototype.scrollIntoView) {
  Element.prototype.scrollIntoView = () => {};
}

// jsdom não faz layout, o que quebra o middleware `hide` do floating-ui
// (usado pelo Popover/Combobox do Mantine para posicionar dropdowns) de
// duas formas que só juntas resolvem:
// 1. `document.documentElement.clientWidth/clientHeight` (o retângulo da
//    viewport, via `getViewportRect`) é 0 por padrão — qualquer elemento
//    fica "fora" dessa viewport degenerada.
// 2. `getBoundingClientRect` devolve um retângulo 0x0 encostado em (0,0) —
//    mesmo com a viewport corrigida, `getSideOffsets` subtrai a própria
//    largura/altura do elemento do cálculo de overflow; com width/height
//    zero essa margem some e o encosto exato em (0,0) já conta como
//    "clipado" (`overflow[lado] >= 0`).
// Sem os dois, `Select` nunca teria suas opções encontráveis em teste —
// o dropdown fica preso em `display: none` mesmo já aberto.
Object.defineProperty(document.documentElement, 'clientWidth', {
  configurable: true,
  value: 1024,
});
Object.defineProperty(document.documentElement, 'clientHeight', {
  configurable: true,
  value: 768,
});
Element.prototype.getBoundingClientRect = () => ({
  width: 100,
  height: 40,
  top: 10,
  left: 10,
  bottom: 50,
  right: 110,
  x: 10,
  y: 10,
  toJSON() {},
});

// A partir do Node 22, `localStorage`/`sessionStorage` são globais nativos
// (experimentais) que exigem flag para funcionar; sem ela, sombreiam as
// implementações do jsdom com algo inutilizável. Substituímos os dois por
// uma implementação em memória equivalente à da Storage API — o registro da
// sessão vive no localStorage, e o login em andamento no sessionStorage
// (design.md da change painel-entra-pelo-emissor, D2).
Object.defineProperty(window, 'localStorage', {
  value: new MemoryStorage(),
  writable: true,
  configurable: true,
});
Object.defineProperty(window, 'sessionStorage', {
  value: new MemoryStorage(),
  writable: true,
  configurable: true,
});

// jsdom não implementa Web Locks (medido em 31/10/2026, design.md da change
// painel-entra-pelo-emissor, Context). O módulo de sessão pede o lock da renovação
// pelo `navigator.locks`; o falso tem exclusão mútua real, como o do navegador.
Object.defineProperty(navigator, 'locks', {
  value: new FakeLockManager(),
  writable: true,
  configurable: true,
});

// Os testes de página rodam como Admin por padrão (design.md da change papeis-no-painel, D11;
// condição do dono de 09/11/2026). Sem sessão, o papel é desconhecido e vale Leitor (D1), e
// toda tela renderizada sem `ProtectedRoute` perderia os botões de escrita. O comportamento de
// Operador e de Leitor só é provado pelos casos que gravam o papel com `signInAsRole`; os casos
// de "sem sessão" chamam `signInAsRole(null)` (ou o `signOutForTest`). O access token vale 15
// min a partir do relógio real; caso com relógio falso grava a sua própria sessão.
beforeEach(() => {
  signInForTest();
});
