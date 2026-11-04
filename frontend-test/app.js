import { api, ensureCsrf, getApiBase, setApiBase } from "./api.js";

const state = {
  session: null,
  lastPrintToken: null,
  lastOnlinePayment: null,
};

const el = (id) => document.getElementById(id);

function log(message, payload) {
  const stamp = new Date().toISOString().slice(11, 19);
  const line = payload === undefined
    ? `[${stamp}] ${message}`
    : `[${stamp}] ${message}\n${typeof payload === "string" ? payload : JSON.stringify(payload, null, 2)}`;
  const box = el("log");
  box.textContent = `${line}\n\n${box.textContent}`.slice(0, 20000);
}

function fillSelect(select, items, map) {
  const current = select.value;
  select.innerHTML = "";
  const placeholder = document.createElement("option");
  placeholder.value = "";
  placeholder.textContent = items.length ? "— select —" : "— empty —";
  select.appendChild(placeholder);
  for (const item of items) {
    const option = document.createElement("option");
    const mapped = map(item);
    option.value = mapped.value;
    option.textContent = mapped.label;
    select.appendChild(option);
  }
  if ([...select.options].some((o) => o.value === current)) {
    select.value = current;
  }
}

function requireSelection(select, label) {
  if (!select.value) {
    throw new Error(`Select a ${label} first.`);
  }
  return select.value;
}

function updateSessionUi(session) {
  state.session = session;
  const pill = el("sessionPill");
  if (!session) {
    pill.textContent = "Not signed in";
    fillSelect(el("tenantSelect"), [], () => ({ value: "", label: "" }));
    return;
  }
  const tenant = session.activeTenantName
    ? `${session.activeTenantName} (${session.activeTenantId})`
    : "no active tenant";
  pill.textContent = `${session.fullName || session.email} · ${session.role} · ${tenant}`;
  fillSelect(
    el("tenantSelect"),
    session.availableTenants || [],
    (t) => ({ value: t.id, label: `${t.name} · ${t.role}` }),
  );
  if (session.activeTenantId) {
    el("tenantSelect").value = session.activeTenantId;
  }
}

async function withUi(action) {
  try {
    await action();
  } catch (error) {
    log(`ERROR ${error.message}`, error.payload || null);
    alert(error.message);
  }
}

async function refreshSession() {
  const { data } = await api("/api/v1/auth/session");
  updateSessionUi(data);
  await ensureCsrf();
  log("Session refreshed", data);
}

async function loadGroups() {
  const { data } = await api("/api/v1/groups?limit=50");
  fillSelect(el("groupSelect"), data.items || [], (g) => ({
    value: g.id,
    label: `${g.name} · ${g.subject || "—"} · fee ${g.monthlyFee}`,
  }));
  log(`Loaded ${data.items?.length ?? 0} groups`);
}

async function loadStudents() {
  const { data } = await api("/api/v1/students?limit=50");
  fillSelect(el("studentSelect"), data.items || [], (s) => ({
    value: s.id,
    label: `${s.fullName} · ${s.studentCode}`,
  }));
  log(`Loaded ${data.items?.length ?? 0} students`);
}

async function loadSessions() {
  const groupId = requireSelection(el("groupSelect"), "group");
  const { data } = await api(`/api/v1/groups/${groupId}/sessions`);
  const items = Array.isArray(data) ? data : (data.items || []);
  fillSelect(el("sessionSelect"), items, (s) => ({
    value: s.id,
    label: `${s.title} · ${s.startsAt}`,
  }));
  log(`Loaded ${items.length} sessions`);
}

async function loadExams() {
  const { data } = await api("/api/v1/exams?limit=50");
  fillSelect(el("examSelect"), data.items || [], (e) => ({
    value: e.id,
    label: `${e.title} · ${e.status} · ${e.totalMarks}`,
  }));
  log(`Loaded ${data.items?.length ?? 0} exams`);
}

async function loadInvoices() {
  const { data } = await api("/api/v1/invoices?limit=50");
  fillSelect(el("invoiceSelect"), data.items || [], (i) => ({
    value: i.id,
    label: `${i.number} · ${i.studentName || i.studentId} · bal ${i.balance} · ${i.status}`,
  }));
  log(`Loaded ${data.items?.length ?? 0} invoices`);
}

el("apiBase").value = getApiBase();

el("saveApiBase").addEventListener("click", () => {
  setApiBase(el("apiBase").value.trim());
  log(`API base set to ${getApiBase()}`);
});

el("refreshSession").addEventListener("click", () => withUi(refreshSession));

el("loginBtn").addEventListener("click", () => withUi(async () => {
  const body = {
    email: el("loginEmail").value.trim(),
    password: el("loginPassword").value,
  };
  const tenant = el("loginTenantId").value.trim();
  if (tenant) {
    body.tenantId = tenant;
  }
  const { data } = await api("/api/v1/auth/login", { method: "POST", body });
  updateSessionUi(data.session);
  await ensureCsrf();
  log("Signed in", data);
  if (data.session?.activeTenantId) {
    await loadGroups();
    await loadStudents();
  }
}));

el("logoutBtn").addEventListener("click", () => withUi(async () => {
  await api("/api/v1/auth/logout", { method: "POST" });
  updateSessionUi(null);
  log("Signed out");
}));

el("switchTenantBtn").addEventListener("click", () => withUi(async () => {
  const tenantId = requireSelection(el("tenantSelect"), "tenant");
  const { data } = await api("/api/v1/auth/switch-tenant", {
    method: "POST",
    body: { tenantId },
  });
  updateSessionUi(data.session);
  await ensureCsrf();
  log("Switched tenant", data);
  await loadGroups();
  await loadStudents();
}));

el("createGroupBtn").addEventListener("click", () => withUi(async () => {
  const { data } = await api("/api/v1/groups", {
    method: "POST",
    body: {
      name: el("groupName").value.trim(),
      description: null,
      subject: el("groupSubject").value.trim() || null,
      monthlyFee: Number(el("groupFee").value),
      capacity: null,
      academicYear: el("groupYear").value.trim(),
    },
  });
  log("Created group", data);
  await loadGroups();
  el("groupSelect").value = data.id;
}));

el("loadGroupsBtn").addEventListener("click", () => withUi(loadGroups));

el("createStudentBtn").addEventListener("click", () => withUi(async () => {
  const { data } = await api("/api/v1/students", {
    method: "POST",
    body: {
      fullName: el("studentName").value.trim(),
      studentCode: null,
      guardianName: el("guardianName").value.trim() || null,
      guardianPhone: el("guardianPhone").value.trim() || null,
      guardianEmail: el("guardianEmail").value.trim() || null,
      dateOfBirth: null,
      gender: null,
      notes: "synthetic frontend-test",
    },
  });
  log("Created student", data);
  await loadStudents();
  el("studentSelect").value = data.id;
}));

el("loadStudentsBtn").addEventListener("click", () => withUi(loadStudents));

el("enrollBtn").addEventListener("click", () => withUi(async () => {
  const groupId = requireSelection(el("groupSelect"), "group");
  const studentId = requireSelection(el("studentSelect"), "student");
  await api(`/api/v1/groups/${groupId}/enrollments`, {
    method: "POST",
    body: { studentId },
  });
  log(`Enrolled student ${studentId} in group ${groupId}`);
}));

el("createSessionBtn").addEventListener("click", () => withUi(async () => {
  const groupId = requireSelection(el("groupSelect"), "group");
  const startsAt = new Date();
  const endsAt = new Date(startsAt.getTime() + 60 * 60 * 1000);
  const { data } = await api(`/api/v1/groups/${groupId}/sessions`, {
    method: "POST",
    body: {
      title: el("sessionTitle").value.trim(),
      startsAt: startsAt.toISOString(),
      endsAt: endsAt.toISOString(),
      location: null,
    },
  });
  log("Created class session", data);
  await loadSessions();
  el("sessionSelect").value = data.id;
}));

el("loadSessionsBtn").addEventListener("click", () => withUi(loadSessions));

el("markPresentBtn").addEventListener("click", () => withUi(async () => {
  const classSessionId = requireSelection(el("sessionSelect"), "session");
  const studentId = requireSelection(el("studentSelect"), "student");
  const { data } = await api("/api/v1/attendance", {
    method: "POST",
    body: {
      classSessionId,
      entries: [{ studentId, status: "Present", notes: null }],
    },
  });
  log("Attendance upserted", data);
}));

el("createExamBtn").addEventListener("click", () => withUi(async () => {
  const groupId = requireSelection(el("groupSelect"), "group");
  const { data } = await api("/api/v1/exams", {
    method: "POST",
    body: {
      groupId,
      title: el("examTitle").value.trim(),
      instructions: el("examInstructions").value.trim() || null,
      questions: [{
        text: el("examQuestion").value.trim(),
        marks: Number(el("examMarks").value),
        answerKey: el("examAnswer").value.trim() || null,
      }],
      generateFromAi: false,
      aiPrompt: null,
    },
  });
  log("Created exam", data);
  await loadExams();
  el("examSelect").value = data.id;
}));

el("approveExamBtn").addEventListener("click", () => withUi(async () => {
  const examId = requireSelection(el("examSelect"), "exam");
  const { data } = await api(`/api/v1/exams/${examId}/approve`, { method: "POST" });
  log("Approved exam", data);
  await loadExams();
}));

el("gradeExamBtn").addEventListener("click", () => withUi(async () => {
  const examId = requireSelection(el("examSelect"), "exam");
  const studentId = requireSelection(el("studentSelect"), "student");
  const score = Number(el("examMarks").value);
  const { data } = await api(`/api/v1/exams/${examId}/grades`, {
    method: "POST",
    body: { marks: [{ studentId, score, notes: null }] },
  });
  log("Graded exam", data);
}));

el("printExamBtn").addEventListener("click", () => withUi(async () => {
  const examId = requireSelection(el("examSelect"), "exam");
  const { data } = await api(`/api/v1/exams/${examId}/print-assignments`, { method: "POST" });
  const first = data.assignments?.[0];
  state.lastPrintToken = first?.qrToken || null;
  el("printResult").textContent = first
    ? `QR token ready for ${first.studentName}. Print URL: ${first.printUrl}`
    : "No assignments returned (enroll a student first).";
  log("Print assignments", data);
}));

el("resolvePrintBtn").addEventListener("click", () => withUi(async () => {
  if (!state.lastPrintToken) {
    throw new Error("Generate print assignments first.");
  }
  const { data } = await api(`/api/v1/print/exams/${encodeURIComponent(state.lastPrintToken)}`);
  el("printResult").textContent = `Resolved: ${data.studentName} · ${data.examTitle} · marks ${data.totalMarks}`;
  log("Resolved print token", { ...data, qrPngBase64: data.qrPngBase64 ? "[omitted]" : null });
}));

el("loadExamsBtn").addEventListener("click", () => withUi(loadExams));

el("createInvoiceBtn").addEventListener("click", () => withUi(async () => {
  const studentId = requireSelection(el("studentSelect"), "student");
  const groupId = el("groupSelect").value || null;
  const today = new Date();
  const issue = today.toISOString().slice(0, 10);
  const dueDate = new Date(today.getTime() + 7 * 86400000).toISOString().slice(0, 10);
  const amount = Number(el("groupFee").value) || 200;
  const { data } = await api("/api/v1/invoices", {
    method: "POST",
    body: {
      studentId,
      groupId,
      issueDate: issue,
      dueDate,
      lines: [{ description: "Monthly dues", quantity: 1, unitAmount: amount }],
      notes: "synthetic frontend-test",
    },
  });
  log("Created invoice", data);
  await loadInvoices();
  el("invoiceSelect").value = data.id;
}));

el("loadInvoicesBtn").addEventListener("click", () => withUi(loadInvoices));

el("cashPayBtn").addEventListener("click", () => withUi(async () => {
  const studentId = requireSelection(el("studentSelect"), "student");
  const invoiceId = requireSelection(el("invoiceSelect"), "invoice");
  const invoiceLabel = el("invoiceSelect").selectedOptions[0]?.textContent || "";
  const balanceMatch = /bal\s+([\d.]+)/.exec(invoiceLabel);
  const amount = balanceMatch ? Number(balanceMatch[1]) : Number(el("groupFee").value);
  const { data } = await api("/api/v1/payments", {
    method: "POST",
    idempotent: "cash",
    body: {
      studentId,
      amount,
      method: "Cash",
      allocations: [{ invoiceId, amount }],
      notes: "TEST ONLY cash via frontend-test",
    },
  });
  el("paymentResult").textContent = `Cash payment ${data.number}: ${data.status} · ${data.amount}`;
  log("Cash payment (TEST ONLY)", data);
}));

el("onlinePayBtn").addEventListener("click", () => withUi(async () => {
  const studentId = requireSelection(el("studentSelect"), "student");
  const invoiceId = requireSelection(el("invoiceSelect"), "invoice");
  const invoiceLabel = el("invoiceSelect").selectedOptions[0]?.textContent || "";
  const balanceMatch = /bal\s+([\d.]+)/.exec(invoiceLabel);
  const amount = balanceMatch ? Number(balanceMatch[1]) : Number(el("groupFee").value);
  const { data } = await api("/api/v1/payments", {
    method: "POST",
    idempotent: "online",
    body: {
      studentId,
      amount,
      method: "Online",
      allocations: [{ invoiceId, amount }],
      notes: "TEST ONLY FakePayment checkout",
    },
  });
  state.lastOnlinePayment = data;
  const orderId = data.checkoutUrl ? data.checkoutUrl.split("/").pop() : null;
  el("paymentResult").textContent =
    `Online TEST ONLY payment ${data.number}: ${data.status}. Checkout host is payments.local.test (not live). Order ${orderId || "?"}`;
  log("Online FakePayment checkout (TEST ONLY)", data);
}));

el("fakeWebhookBtn").addEventListener("click", () => withUi(async () => {
  const payment = state.lastOnlinePayment;
  if (!payment?.checkoutUrl) {
    throw new Error("Create an Online FakePayment checkout first.");
  }
  const orderId = payment.checkoutUrl.split("/").pop();
  const body = {
    eventId: `evt-frontend-${Date.now()}`,
    orderId,
    amount: payment.amount,
    currency: payment.currency || "EGP",
    success: true,
    merchantOrderId: payment.id.replaceAll("-", ""),
  };
  const { data } = await api("/api/v1/payment-webhooks/FakePayment?hmac=fake", {
    method: "POST",
    headers: { "X-Paymob-Signature": "fake" },
    body,
  });
  el("paymentResult").textContent = `FakePayment webhook (TEST ONLY): ${JSON.stringify(data)}`;
  log("FakePayment webhook completed (TEST ONLY)", data);
}));

el("dashboardBtn").addEventListener("click", () => withUi(async () => {
  const { data } = await api("/api/v1/reports/dashboard");
  el("reportOut").textContent = JSON.stringify(data, null, 2);
  log("Dashboard", data);
}));

el("paymentsReportBtn").addEventListener("click", () => withUi(async () => {
  const { data } = await api("/api/v1/reports/payments");
  el("reportOut").textContent = JSON.stringify(data, null, 2);
  log("Payments report", data);
}));

el("listPaymentsBtn").addEventListener("click", () => withUi(async () => {
  const { data } = await api("/api/v1/payments?limit=50");
  el("reportOut").textContent = JSON.stringify(data, null, 2);
  log("Payments list", data);
}));

withUi(async () => {
  try {
    await refreshSession();
    if (state.session?.activeTenantId) {
      await loadGroups();
      await loadStudents();
    }
  } catch (error) {
    if (error.status === 401) {
      log("No active session yet — sign in to begin.");
      return;
    }
    throw error;
  }
});
