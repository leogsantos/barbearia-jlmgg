// Guardamos o pedido em andamento, sem confirmar no navegador que a conta existe.
let emailSolicitado = "";
let codigoInformado = "";
let pedidoEmAndamento = false;

function forgotShowStep(n) {
  for (let i = 0; i < 4; i++) {
    const p = document.getElementById("forgot-step-" + i);
    if (p) p.classList.toggle("active", i === n);
  }
}

function mostrarMensagem(id, mensagem) {
  const elemento = document.getElementById(id);
  elemento.textContent = mensagem;
  elemento.style.display = mensagem ? "block" : "none";
}

function bloquearAcoes(bloqueado) {
  pedidoEmAndamento = bloqueado;
  document.getElementById("forgot-email").disabled = bloqueado;
  document.querySelectorAll("[data-recovery-action]").forEach(botao => {
    botao.disabled = bloqueado;
  });
}

function limparCredenciais() {
  codigoInformado = "";
  document.getElementById("forgot-code").value = "";
  document.getElementById("new-pass").value = "";
  document.getElementById("new-pass2").value = "";
  checkStrength("");
}

function alterarEmail() {
  if (pedidoEmAndamento) return;
  // Reenvio continua usando o destinatário do pedido anterior. Só esta ação
  // encerra esse contexto; o novo endereço só passa a valer após outro envio.
  emailSolicitado = "";
  limparCredenciais();
  ["forgot-email-erro", "forgot-code-erro", "forgot-password-erro", "forgot-status"]
    .forEach(id => mostrarMensagem(id, ""));
  forgotShowStep(0);
  document.getElementById("forgot-email").focus();
}

// O servidor envia o código e devolve uma mensagem genérica, inclusive para conta
// ausente ou pedido limitado. A tela nunca interpreta esse retorno como conta encontrada.
async function sendCode() {
  if (pedidoEmAndamento) return;
  const campoEmail = document.getElementById("forgot-email");
  const email = emailSolicitado || campoEmail.value.trim();
  mostrarMensagem("forgot-email-erro", "");
  mostrarMensagem("forgot-code-erro", "");
  mostrarMensagem("forgot-password-erro", "");
  mostrarMensagem("forgot-status", "");
  // O reenvio usa o destinatário já validado. Um autofill ou alteração do campo
  // oculto não pode misturar a validação de outro endereço com esse contexto.
  if (!emailSolicitado && (!email || email.length > 150 || !campoEmail.checkValidity())) {
    forgotShowStep(0);
    mostrarMensagem("forgot-email-erro", "Informe um e-mail válido.");
    return;
  }

  bloquearAcoes(true);
  try {
    const resp = await fetch("/Account/SolicitarRedefinicao", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email })
    });
    const data = await resp.json();
    if (!resp.ok || data.ok !== true) {
      mostrarMensagem("forgot-status", "Não foi possível solicitar o código. Tente novamente.");
      return;
    }
    emailSolicitado = email;
    limparCredenciais();
    mostrarMensagem("forgot-status", "Se houver uma conta ativa para este e-mail, enviaremos as instruções de recuperação. O código vale por 15 minutos. Aguarde ao menos um minuto antes de reenviar.");
    forgotShowStep(1);
  } catch {
    mostrarMensagem("forgot-status", "Não foi possível conectar ao servidor. Tente novamente.");
  } finally {
    bloquearAcoes(false);
  }
}

// Esta etapa confere só o formato. Valor, validade e uso único são conferidos
// no servidor ao enviar o código junto com a nova senha; não existe código fixo.
function verifyCode() {
  if (pedidoEmAndamento) return;
  const code = document.getElementById("forgot-code").value.trim();
  mostrarMensagem("forgot-code-erro", "");
  if (!emailSolicitado) {
    forgotShowStep(0);
    return;
  }
  if (!/^\d{6}$/.test(code)) {
    mostrarMensagem("forgot-code-erro", "Informe os seis dígitos recebidos por e-mail.");
    return;
  }
  codigoInformado = code;
  mostrarMensagem("forgot-password-erro", "");
  forgotShowStep(2);
}

async function saveNewPass() {
  if (pedidoEmAndamento) return;
  mostrarMensagem("forgot-password-erro", "");
  const p1 = document.getElementById("new-pass").value;
  const p2 = document.getElementById("new-pass2").value;
  if (!emailSolicitado || !/^\d{6}$/.test(codigoInformado)) {
    forgotShowStep(emailSolicitado ? 1 : 0);
    return;
  }
  if (p1.trim().length === 0 || p1.length < 8 || p1.length > 128) {
    mostrarMensagem("forgot-password-erro", "A senha deve conter entre 8 e 128 caracteres.");
    return;
  }
  if (p1 !== p2) {
    mostrarMensagem("forgot-password-erro", "As senhas não coincidem.");
    return;
  }
  bloquearAcoes(true);
  try {
    const resp = await fetch("/Account/RedefinirSenha", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email: emailSolicitado, codigo: codigoInformado, novaSenha: p1 })
    });
    const data = await resp.json();
    if (!resp.ok || data.ok !== true) {
      mostrarMensagem("forgot-password-erro", typeof data.erro === "string"
        ? data.erro : "Não foi possível redefinir a senha. Tente novamente.");
      return;
    }
    // Só exibimos sucesso depois da confirmação do servidor e retiramos os valores
    // dos campos. O código já consumido não fica guardado para outra tentativa na tela.
    limparCredenciais();
    emailSolicitado = "";
    mostrarMensagem("forgot-status", "");
    forgotShowStep(3);
  } catch {
    mostrarMensagem("forgot-password-erro", "Não foi possível conectar ao servidor. Tente novamente.");
  } finally {
    bloquearAcoes(false);
  }
}

function togglePass(id, icon) {
  const inp = document.getElementById(id);
  if (inp.type === "password") {
    inp.type = "text";
    icon.classList.replace("ti-eye", "ti-eye-off");
  } else {
    inp.type = "password";
    icon.classList.replace("ti-eye-off", "ti-eye");
  }
}

const STRENGTH_LEVELS = [
  { w: "20%", bg: "#e53935", label: "Muito fraca" },
  { w: "40%", bg: "#ef6c00", label: "Fraca" },
  { w: "60%", bg: "#fbc02d", label: "Razoável" },
  { w: "80%", bg: "#7cb342", label: "Boa" },
  { w: "100%", bg: "#2e7d32", label: "Forte" },
];
function _strengthScore(v) {
  let s = 0;
  if (v.length >= 8)          s++;
  if (/[A-Z]/.test(v))        s++;
  if (/[0-9]/.test(v))        s++;
  if (/[^A-Za-z0-9]/.test(v)) s++;
  if (v.length >= 12)          s++;
  return Math.min(s, 4);
}
function checkStrength(v) {
  const idx = v.length ? _strengthScore(v) : 0;
  const l   = v.length ? STRENGTH_LEVELS[idx] : null;
  document.getElementById("strength-fill2").style.width      = l ? l.w  : "0%";
  document.getElementById("strength-fill2").style.background = l ? l.bg : "";
  document.getElementById("strength-label2").textContent     = l ? l.label : "Digite uma senha";
}
