# Portal Horizon

O staging gera URLs em `/game/v/<sha256>/` e mantém `/game/build.json` como entrada autenticada. Uma mudança de conteúdo invalida a revisão anterior. A revalidação usa cache privado e `ETag` vinculado à sessão. Após logout, a sessão anterior recebe `401` mesmo se enviar um validador em cache. Preserve o staging anterior junto com sua versão do Worker para rollback.

Portal de convite para o futuro player Unity WebGL. A página inicial funciona em PC e celular. O painel privado lista nome, presença e último acesso. A UI aguarda a build local do AGY e ativa **Jogar** quando o manifesto está disponível.

## Rodar localmente

Requer Node.js 24 ou superior. Execute no diretório `native-web/portal`. No PowerShell com política que bloqueia shims `.ps1`, use `npm.cmd` e `npx.cmd`.

```sh
npm ci
npm test
npm run db:local
npm run invite -- "Ana D'Ávila" 30
npx wrangler d1 execute horizon-portal --local --file .wrangler/invite-<id>.sql
node tools/invite.mjs --admin-token
```

O gerador de convite imprime o caminho do SQL, o nome e o código que você entrega ao convidado. O arquivo local contém o hash, o nome e a validade. Use a saída de `--admin-token` como valor de `ADMIN_TOKEN` em um arquivo local `.dev.vars`, no formato `ADMIN_TOKEN=…`. Depois, rode `npm run dev` e abra `https://localhost:8787`. O Wrangler utiliza um certificado de desenvolvimento local. Abra `/admin/login` para autenticar a chave de administração.

O convite é individual, vinculado ao nome informado e reutilizável até expirar ou ser revogado. Cada convite tem uma sessão ativa por vez. Nova entrada encerra a anterior. A validade da sessão do jogador é de até oito horas e a do administrador é de 30 minutos. As sessões ficam no D1 com tokens aleatórios armazenados como hashes. Os cookies usam `Secure`, `HttpOnly` e `SameSite=Strict`. Alterar a chave administrativa invalida as sessões administrativas emitidas com a chave anterior.

O portal e a página de jogo enviam heartbeat a cada dois minutos. O painel mostra **Online** quando existe uma sessão válida e o último sinal tem menos de seis minutos. Fechar a aba deixa a presença expirar. Sair da conta ou revogar o convite muda o próximo resultado do painel para **Offline**. A hora aparece no fuso do navegador.

Para revogar um convite, rode `npm run invite -- --revoke <id>` e aplique o SQL gerado ao banco correspondente com `wrangler d1 execute`. Use `--local` para o banco de teste e `--remote` para o ambiente implantado.

## Receber a build WebGL do AGY

```sh
npm run unity:stage -- "<diretório-da-build-WebGL>"
```

O script espera o layout padrão `Build/`, com um loader, um framework, um arquivo de dados e um WASM. Também aceita `StreamingAssets/` com arquivos de dados locais. O manifesto é gerado em `public/game/build.json`, e o loader é iniciado pelo portal na rota autenticada `/play`. Arquivos `.gz` e `.br` recebem os cabeçalhos de codificação e tipo apropriados. A integração foi preparada para a build Unity sem threads. A primeira build real ainda precisa de uma verificação do loader, áudio, controles e tempo de carregamento em navegador.

O limite por arquivo de Workers Static Assets é 25 MiB. O script divide recursos maiores em partes locais de 24 MiB. O Worker entrega os bytes na ordem original com uma única resposta autenticada por recurso. O limite de 44 partes por arquivo reserva seis subrequisições para autenticação e consultas de ativos e manifesto. Para preparar uma nova build, arquive primeiro a pasta local `public/game`. Essa pasta fica fora do Git e contém apenas dados para o próximo deploy autorizado. [Limites de Workers](https://developers.cloudflare.com/workers/platform/limits/) · [Respostas e compressão](https://developers.cloudflare.com/workers/runtime-apis/response/)

## Implantação HTTPS futura

O projeto usa Workers Free, Static Assets e D1. O arquivo `wrangler.jsonc` inclui um ID D1 de exemplo e aponta para HTTPS em `workers.dev`, com URLs de preview por versão desativadas. O Worker redireciona HTTP, adiciona HSTS e autentica as rotas do painel e da build. Para um domínio próprio, declare uma rota de domínio personalizado no Wrangler e ajuste `workers_dev` conforme a URL desejada. [workers.dev](https://developers.cloudflare.com/workers/configuration/routing/workers-dev/) · [Configuração do Wrangler](https://developers.cloudflare.com/workers/wrangler/configuration/)

O limite padrão de login é de oito tentativas por minuto por IP para cada papel. As demais rotas de API compartilham 60 chamadas por minuto por IP. A Cloudflare aplica esses limites de forma aproximada por localidade. O D1 também impede gravações de heartbeat mais frequentes que o intervalo programado, com cinco segundos de tolerância. Com 50 jogadores conectados por oito horas, a cadência produz cerca de 12 mil heartbeats, além de logins e carregamentos. O plano Free inclui 100 mil chamadas de Worker, 100 mil linhas escritas e 5 milhões de linhas lidas por dia, com cotas compartilhadas pela conta. [Rate Limiting](https://developers.cloudflare.com/workers/runtime-apis/bindings/rate-limit/) · [Cotas D1](https://developers.cloudflare.com/d1/platform/pricing/) · [Cotas Workers](https://developers.cloudflare.com/workers/platform/limits/)

Quando houver autorização para publicar:

1. Autentique o Wrangler, crie o banco com `npx wrangler d1 create horizon-portal` e substitua o ID de exemplo.
2. Gere uma chave administrativa exclusiva para esse ambiente. Guarde-a em um arquivo de segredos fora do Git para a publicação inicial.
3. Aplique `npx wrangler d1 migrations apply horizon-portal --remote` e carregue os convites aprovados por SQL.
4. Execute `npm test` e `npm run deploy:check`. O segundo comando empacota em modo `--dry-run`.
5. Implante com `npx wrangler deploy --secrets-file <arquivo-local-de-segredos>` ou configure `ADMIN_TOKEN` como segredo do Worker.

Os testes exercitam o Worker com a migração SQL real no SQLite, incluindo autenticação, rotação e expiração de sessão, revogação, presença, rate limiting, proteção de rotas e entrega de bytes da build sintética. A suíte inclui um teste de integração com workerd, D1, Rate Limit e Static Assets locais. A mídia Unity, estados do Wrangler e arquivos de segredos são ignorados pelo Git.
