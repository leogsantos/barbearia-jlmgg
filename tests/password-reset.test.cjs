const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../src/BarberShop.Web/wwwroot/js/password-reset.js'), 'utf8');

// Exercita o JavaScript servido pela página, sem substituir sua lógica. O DOM
// reduzido e o fetch capturado permitem verificar o JSON enviado e os estados.
function page(fetchResult = async () => ({ ok: true, json: async () => ({ ok: true }) })) {
  const elements = new Map();
  const buttons = [{ disabled: false }, { disabled: false }];
  function element(id) {
    if (!elements.has(id)) elements.set(id, {
      value: '', textContent: '', style: {}, active: id === 'forgot-step-0',
      focus() { this.focused = true; },
      checkValidity() { return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(this.value); },
      classList: { toggle(name, enabled) { element(id).active = enabled; } }
    });
    return elements.get(id);
  }
  const calls = [];
  const context = vm.createContext({
    document: { getElementById: element, querySelectorAll: () => buttons },
    fetch: async (url, options) => {
      calls.push({ url, body: JSON.parse(options.body) });
      return fetchResult(url, options);
    }
  });
  vm.runInContext(source, context);
  element('forgot-email').value = 'cliente@tests.example';
  return { context, element, buttons, calls };
}

async function enterCode(p, code = '837291') {
  await p.context.sendCode();
  p.element('forgot-code').value = code;
  p.context.verifyCode();
  p.element('new-pass').value = 'NovaSenhaDeTeste123!';
  p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
}

test('encaminha o código digitado ao servidor e só então mostra sucesso', async () => {
  const p = page();
  await enterCode(p);
  assert.equal(p.element('forgot-step-2').active, true);
  assert.equal(p.calls.length, 1);
  await p.context.saveNewPass();
  assert.deepEqual(p.calls[1], { url: '/Account/RedefinirSenha', body: {
    email: 'cliente@tests.example', codigo: '837291', novaSenha: 'NovaSenhaDeTeste123!'
  } });
  assert.equal(p.element('forgot-step-3').active, true);
  assert.equal(p.element('forgot-code').value, '');
  assert.equal(p.element('new-pass').value, '');
  assert.equal(p.element('new-pass2').value, '');
});

test('aceita seis dígitos sem código fixo e rejeita somente formato inválido na etapa local', async () => {
  const p = page();
  await p.context.sendCode();
  for (const invalid of ['123', 'abcdef', '1234567']) {
    p.element('forgot-code').value = invalid;
    p.context.verifyCode();
    assert.equal(p.element('forgot-step-1').active, true);
  }
  p.element('forgot-code').value = '049572';
  p.context.verifyCode();
  assert.equal(p.element('forgot-step-2').active, true);
  assert.equal(p.calls.length, 1);
});

test('não mostra sucesso quando o servidor rejeita o código', async () => {
  const p = page(async url => ({ ok: !url.endsWith('RedefinirSenha'), json: async () =>
    url.endsWith('RedefinirSenha') ? { ok: false, erro: 'Código inválido ou expirado.' } : { ok: true }
  }));
  await enterCode(p);
  await p.context.saveNewPass();
  assert.equal(p.element('forgot-step-2').active, true);
  assert.equal(p.element('forgot-step-3').active, false);
  assert.equal(p.element('forgot-password-erro').textContent, 'Código inválido ou expirado.');
  assert.ok(p.buttons.every(button => !button.disabled));
});

test('falhas de rede e JSON não deixam os botões bloqueados nem confirmam a troca', async () => {
  for (const fail of [async () => { throw new Error('offline'); }, async () => ({ ok: false, json: async () => { throw new Error('html'); } })]) {
    let failReset = false;
    const p = page(async (url, options) => failReset ? fail() : ({ ok: true, json: async () => ({ ok: true }) }));
    await enterCode(p);
    failReset = true;
    await p.context.saveNewPass();
    assert.equal(p.element('forgot-step-3').active, false);
    assert.match(p.element('forgot-password-erro').textContent, /Não foi possível/);
    assert.ok(p.buttons.every(button => !button.disabled));
  }
});

test('duplo clique dispara só um pedido e mantém resposta genérica', async () => {
  let release;
  const pending = new Promise(resolve => { release = resolve; });
  const p = page(async () => { await pending; return { ok: true, json: async () => ({ ok: true }) }; });
  const first = p.context.sendCode();
  await p.context.sendCode();
  assert.equal(p.calls.length, 1);
  assert.ok(p.buttons.every(button => button.disabled));
  release();
  await first;
  assert.match(p.element('forgot-status').textContent, /Se houver uma conta ativa/);
  assert.ok(p.buttons.every(button => !button.disabled));
});

test('reenvio mantém o destinatário original e limpa código e senhas', async () => {
  const p = page();
  await enterCode(p);
  p.element('forgot-email').value = 'outro@tests.example';
  await p.context.sendCode();
  assert.equal(p.calls[1].body.email, 'cliente@tests.example');
  assert.equal(p.element('forgot-step-1').active, true);
  assert.equal(p.element('forgot-code').value, '');
  assert.equal(p.element('new-pass').value, '');
});

test('senha curta, longa ou confirmação diferente não chega ao servidor', async () => {
  const p = page();
  await enterCode(p);
  for (const [password, confirmation] of [['curta', 'curta'], ['x'.repeat(129), 'x'.repeat(129)], ['SenhaValida123!', 'outra']]) {
    p.element('new-pass').value = password;
    p.element('new-pass2').value = confirmation;
    await p.context.saveNewPass();
  }
  assert.equal(p.calls.length, 1);
  assert.equal(p.element('forgot-step-2').active, true);
});

test('chamar salvar diretamente não pula o pedido de e-mail nem o formato do código', async () => {
  const p = page();
  p.element('new-pass').value = 'NovaSenhaDeTeste123!';
  p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
  await p.context.saveNewPass();
  assert.equal(p.calls.length, 0);
  await p.context.sendCode();
  p.element('forgot-code').value = 'ABC123';
  p.context.verifyCode();
  p.element('new-pass').value = 'NovaSenhaDeTeste123!';
  p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
  await p.context.saveNewPass();
  assert.equal(p.calls.length, 1);
  assert.equal(p.element('forgot-step-1').active, true);
});

test('mensagem do servidor é texto e resposta HTTP de erro não pode confirmar sucesso', async () => {
  const message = '<img src=x onerror=alert(1)>';
  const p = page(async url => ({ ok: !url.endsWith('RedefinirSenha'), json: async () =>
    url.endsWith('RedefinirSenha') ? { ok: true, erro: message } : { ok: true }
  }));
  await enterCode(p);
  await p.context.saveNewPass();
  assert.equal(p.element('forgot-password-erro').textContent, message);
  assert.equal(p.element('forgot-password-erro').innerHTML, undefined);
  assert.equal(p.element('forgot-step-3').active, false);
});

test('duplo clique em salvar envia só uma redefinição', async () => {
  let release;
  const pending = new Promise(resolve => { release = resolve; });
  const p = page(async url => {
    if (url.endsWith('RedefinirSenha')) await pending;
    return { ok: true, json: async () => ({ ok: true }) };
  });
  await enterCode(p);
  const saving = p.context.saveNewPass();
  await p.context.saveNewPass();
  assert.equal(p.calls.length, 2);
  release();
  await saving;
  assert.equal(p.element('forgot-step-3').active, true);
});

for (const step of [1, 2]) {
  test(`alterar e-mail na etapa ${step} limpa o contexto antes de enviar para o novo endereço`, async () => {
    const p = page();
    if (step === 2) await enterCode(p);
    else await p.context.sendCode();
    p.element('forgot-code').value = '837291';
    p.element('new-pass').value = 'SenhaDoPedidoAnterior123!';
    p.element('new-pass2').value = 'SenhaDoPedidoAnterior123!';
    for (const id of ['forgot-email-erro', 'forgot-code-erro', 'forgot-password-erro', 'forgot-status']) {
      p.context.mostrarMensagem(id, 'Mensagem do pedido anterior');
    }

    p.context.alterarEmail();

    assert.equal(p.element('forgot-step-0').active, true);
    assert.equal(p.element('forgot-email').value, 'cliente@tests.example');
    assert.equal(p.element('forgot-email').focused, true);
    for (const id of ['forgot-code', 'new-pass', 'new-pass2']) assert.equal(p.element(id).value, '');
    for (const id of ['forgot-email-erro', 'forgot-code-erro', 'forgot-password-erro', 'forgot-status']) {
      assert.equal(p.element(id).textContent, '');
      assert.equal(p.element(id).style.display, 'none');
    }
    assert.equal(p.element('strength-fill2').style.width, '0%');

    // Mesmo que alguém tente pular a tela, o pedido anterior não é reutilizado.
    p.element('forgot-code').value = '837291';
    p.context.verifyCode();
    p.element('new-pass').value = 'NovaSenhaDeTeste123!';
    p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
    await p.context.saveNewPass();
    assert.equal(p.calls.length, 1);
    assert.equal(p.element('forgot-step-0').active, true);

    p.element('forgot-email').value = 'corrigido@tests.example';
    await p.context.sendCode();
    assert.equal(p.calls[1].body.email, 'corrigido@tests.example');
    p.element('forgot-code').value = '492837';
    p.context.verifyCode();
    p.element('new-pass').value = 'NovaSenhaDeTeste123!';
    p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
    await p.context.saveNewPass();
    assert.equal(p.calls[2].body.email, 'corrigido@tests.example');
    assert.equal(p.calls[2].body.codigo, '492837');
    assert.equal(p.element('forgot-step-3').active, true);
  });
}

for (const operation of ['sendCode', 'saveNewPass']) {
  test(`alterar e-mail não interrompe ${operation} em andamento`, async () => {
    let release;
    let blockNext = false;
    const pending = new Promise(resolve => { release = resolve; });
    const p = page(async () => {
      if (blockNext) await pending;
      return { ok: true, json: async () => ({ ok: true }) };
    });
    await enterCode(p);
    blockNext = true;
    const request = p.context[operation]();
    p.context.alterarEmail();
    assert.equal(p.element('forgot-step-0').active, false);
    assert.equal(p.element('forgot-code').value, '837291');
    assert.equal(p.element('new-pass').value, 'NovaSenhaDeTeste123!');
    assert.ok(p.buttons.every(button => button.disabled));
    release();
    await request;
    assert.ok(p.buttons.every(button => !button.disabled));
  });
}

test('falha no envio depois de alterar e-mail não restaura o pedido antigo', async () => {
  let failNext = false;
  const p = page(async () => {
    if (failNext) throw new Error('offline');
    return { ok: true, json: async () => ({ ok: true }) };
  });
  await enterCode(p);
  p.context.alterarEmail();
  p.element('forgot-email').value = 'corrigido@tests.example';
  failNext = true;
  await p.context.sendCode();
  p.element('forgot-code').value = '837291';
  p.context.verifyCode();
  p.element('new-pass').value = 'NovaSenhaDeTeste123!';
  p.element('new-pass2').value = 'NovaSenhaDeTeste123!';
  await p.context.saveNewPass();
  assert.equal(p.calls.length, 2);
  assert.equal(p.calls[1].body.email, 'corrigido@tests.example');
  assert.equal(p.element('forgot-step-0').active, true);
  assert.ok(p.buttons.every(button => !button.disabled));
});

test('alterar o campo durante o primeiro envio não troca o contexto nem impede o reenvio', async () => {
  let release;
  let firstRequest = true;
  const pending = new Promise(resolve => { release = resolve; });
  const p = page(async () => {
    if (firstRequest) {
      firstRequest = false;
      await pending;
    }
    return { ok: true, json: async () => ({ ok: true }) };
  });
  const sending = p.context.sendCode();
  assert.equal(p.element('forgot-email').disabled, true);
  // Simula autofill/script alterando o valor, mesmo com o campo bloqueado na UI.
  p.element('forgot-email').value = '';
  release();
  await sending;
  assert.equal(p.element('forgot-email').disabled, false);
  assert.equal(p.element('forgot-step-1').active, true);

  await p.context.sendCode();
  assert.equal(p.calls.length, 2);
  assert.equal(p.calls[1].body.email, 'cliente@tests.example');
  assert.equal(p.element('forgot-step-1').active, true);

  p.context.alterarEmail();
  assert.equal(p.element('forgot-step-0').active, true);
  p.element('forgot-email').value = 'corrigido@tests.example';
  await p.context.sendCode();
  assert.equal(p.calls.length, 3);
  assert.equal(p.calls[2].body.email, 'corrigido@tests.example');
  assert.equal(p.element('forgot-email').disabled, false);
});
