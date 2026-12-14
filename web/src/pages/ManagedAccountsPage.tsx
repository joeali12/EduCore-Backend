import { useState, type FormEvent } from "react";
import { PageHeader } from "../components/PageHeader";
import { useAuth } from "../contexts/AuthContext";
import { demoGroups } from "../data/demo";
import { activationUrl, createManagedPreviewAccount, listManagedPreviewAccounts, type ManagedPreviewAccount } from "../services/preview-accounts";

export function ManagedAccountsPage({ ownerId, accountRole }: { ownerId: string; accountRole: "student" | "secretary" }) {
  const { user } = useAuth();
  const isStudent = accountRole === "student";
  const selectableGroups = user?.role === "solo" ? [] : demoGroups;
  const [fullName, setFullName] = useState("");
  const [groupName, setGroupName] = useState("");
  const [accounts, setAccounts] = useState<ManagedPreviewAccount[]>(() => listManagedPreviewAccounts(ownerId, accountRole));
  const [latest, setLatest] = useState<ManagedPreviewAccount | null>(null);
  const [notice, setNotice] = useState("");

  const createAccount = (event: FormEvent) => {
    event.preventDefault();
    const suffix = user?.role === "admin" ? user.tenantName || "alfateh-center" : user?.name || "teacher";
    const account = createManagedPreviewAccount({ ownerId, fullName, role: accountRole, groupName: isStudent ? groupName || undefined : undefined, suffix });
    setAccounts((current) => [account, ...current]);
    setLatest(account);
    setFullName("");
    setGroupName("");
    setNotice("");
  };

  const copyValue = async (value: string, label: string) => {
    try {
      await navigator.clipboard.writeText(value);
      setNotice(`تم نسخ ${label}.`);
    } catch {
      setNotice(`انسخ ${label} من القيمة الظاهرة.`);
    }
  };

  const title = isStudent ? "إضافة طالب" : "إضافة سكرتيرة";
  return <div className="workspace-page">
    <PageHeader title={`${title} (Preview)`} description="هذه الصفحة تجريبية على الجهاز فقط. الحسابات والمجموعات هنا لا تُحفظ في قاعدة البيانات ولا تنشئ عضوية حقيقية." />
    <div className="inline-notice" role="status">وضع Preview — لا تستخدم هذه البيانات كحسابات إنتاج.</div>
    <div className="managed-account-grid">
      <section className="card managed-account-form-card">
        <div className="tool-heading"><span className="tool-glyph ms" aria-hidden="true">{isStudent ? "person_add" : "support_agent"}</span><div><h2>{isStudent ? "بيانات الطالب" : "بيانات السكرتيرة"}</h2><p className="muted">اسم المستخدم بيتولد تلقائيًا وينتهي باسم الجهة.</p></div></div>
        <form className="stack-form" onSubmit={createAccount}>
          <label className="field-label">الاسم بالكامل<input className="input" value={fullName} onChange={(event) => setFullName(event.target.value)} required /></label>
          {isStudent && <label className="field-label">المجموعة<select className="input" value={groupName} onChange={(event) => setGroupName(event.target.value)}><option value="">{user?.role === "solo" ? "أضف مجموعة لمادتك أولًا" : "اختار مجموعة (اختياري)"}</option>{selectableGroups.map((group) => <option key={group.name} value={group.name}>{group.name}</option>)}</select></label>}
          <button className="button primary" type="submit">{isStudent ? "إضافة الطالب" : "إضافة السكرتيرة"}<span className="ms" aria-hidden="true">arrow_back</span></button>
        </form>
        <p className="signup-preview-note">حساب معاينة مرتبط بحسابك على نفس الجهاز. ربطه بباك إند يحتاج endpoint لإنشاء عضوية الطالب أو السكرتيرة.</p>
      </section>

      <section className="card managed-account-instructions">
        <span className="guidance-icon ms" aria-hidden="true">key</span>
        <h2>إزاي الحساب بيتفعل؟</h2>
        <ol><li>أنت تضيف الاسم، وEduCore يطلع اسم مستخدم.</li><li>تبعت له اسم المستخدم ورابط التفعيل.</li><li>هو يفتح الرابط ويختار كلمة المرور بنفسه.</li></ol>
      </section>
    </div>

    {latest && <section className="card generated-account-card"><div className="section-heading"><div><h2>الحساب جاهز للتفعيل</h2><p className="muted">ابعت البيانات دي لصاحب الحساب.</p></div><span className="status status-warn">بانتظار التفعيل</span></div><div className="generated-account-details"><div><small>الاسم</small><b>{latest.fullName}</b></div><div><small>اسم المستخدم</small><b className="username-value" dir="ltr">{latest.username}</b></div>{latest.groupName && <div><small>المجموعة</small><b>{latest.groupName}</b></div>}</div><div className="generated-account-actions"><button type="button" className="button secondary" onClick={() => copyValue(latest.username, "اسم المستخدم")}>نسخ اسم المستخدم</button><button type="button" className="button primary" onClick={() => copyValue(activationUrl(latest.username), "رابط التفعيل")}>نسخ رابط التفعيل</button><a className="button outline" href={activationUrl(latest.username)} target="_blank" rel="noreferrer">فتح صفحة التفعيل</a></div>{notice && <div className="inline-notice" role="status">{notice}</div>}</section>}

    <section className="card managed-account-list"><div className="section-heading"><div><h2>{isStudent ? "طلابك" : "السكرتارية المرتبطة بمركزك"}</h2><p className="muted">الحسابات اللي أضفتها من مساحتك.</p></div><span className="status">{accounts.length} حساب</span></div>{accounts.length === 0 ? <div className="chat-history-empty"><span className="ms">group_add</span><span>لسه مفيش حسابات مضافة.</span></div> : <div className="table-scroll"><table><thead><tr><th>الاسم</th><th>اسم المستخدم</th>{isStudent && <th>المجموعة</th>}<th>الحالة</th><th>التفعيل</th></tr></thead><tbody>{accounts.map((account) => <tr key={account.id}><td><b>{account.fullName}</b></td><td><span className="username-value" dir="ltr">{account.username}</span></td>{isStudent && <td>{account.groupName || "—"}</td>}<td><span className={"status " + (account.status === "active" ? "status-ok" : "status-warn")}>{account.status === "active" ? "مفعّل" : "بانتظار التفعيل"}</span></td><td><a className="text-button" href={activationUrl(account.username)} target="_blank" rel="noreferrer">رابط التفعيل</a></td></tr>)}</tbody></table></div>}</section>
  </div>;
}
