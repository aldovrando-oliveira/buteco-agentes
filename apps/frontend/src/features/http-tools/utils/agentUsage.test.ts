import { describe, expect, it } from 'vitest';
import type { Agent } from '../../agents/types/agent';
import { agentsUsingHttpTool } from './agentUsage';

const agent = (id: string, httpTools?: Agent['httpTools']): Agent =>
  ({ id, name: id, isActive: true, mcpServers: [], httpTools }) as unknown as Agent;

describe('agentsUsingHttpTool', () => {
  it('os agentes com a Ferramenta em httpTools, com a quantidade de operações', () => {
    const usages = agentsUsingHttpTool(
      [
        agent('a', [{ id: 'f1', operationIds: ['o1'] }]),
        agent('b', [
          { id: 'f2', operationIds: ['o9'] },
          { id: 'f1', operationIds: ['o1', 'o2', 'o3'] },
        ]),
        agent('c', [{ id: 'f2', operationIds: ['o9'] }]),
      ],
      'f1',
    );
    expect(usages.map((u) => [u.agent.id, u.operationCount])).toEqual([
      ['a', 1],
      ['b', 3],
    ]);
  });

  it('agente sem a chave httpTools conta como sem vínculo', () => {
    expect(agentsUsingHttpTool([agent('a')], 'f1')).toEqual([]);
  });
});
