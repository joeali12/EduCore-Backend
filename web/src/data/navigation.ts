import type { NavItem, Role } from "../types";

export const roleLabels: Record<Role, string> = {
  admin: "إدارة السنتر",
  teacher: "مدرس",
  student: "بوابة الطالب",
  secretary: "الاستقبال",
  solo: "معلم مستقل",
};

export const navigation: Record<Role, NavItem[]> = {
  admin: [
    { id: "home", label: "يوم المدير", icon: "dashboard" },
    { id: "teachers", label: "إشراف المدرسين", icon: "monitoring" },
    { id: "staff", label: "الفريق والصلاحيات", icon: "badge" },
    { id: "students", label: "الطلاب", icon: "school" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
    { id: "exams", label: "الامتحانات", icon: "quiz" },
    { id: "content", label: "رفع الملفات", icon: "cloud_upload" },
    { id: "collection", label: "التحصيل", icon: "payments" },
    { id: "journal", label: "اليومية والمصروفات", icon: "receipt_long" },
    { id: "parents", label: "رسائل أولياء الأمور", icon: "phone_in_talk" },
  ],
  teacher: [
    { id: "home", label: "لوحة المدرس", icon: "dashboard" },
    { id: "students", label: "الطلاب", icon: "school" },
    { id: "staff", label: "السكرتيرة", icon: "support_agent" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
    { id: "content", label: "رفع الملفات", icon: "cloud_upload" },
    { id: "announcements", label: "إعلانات المجموعة", icon: "campaign" },
    { id: "exams", label: "امتحانات ونتائج", icon: "quiz" },
    { id: "assignments", label: "تسليمات الواجبات", icon: "assignment_turned_in" },
  ],
  student: [
    { id: "home", label: "الرئيسية", icon: "home" },
    { id: "videos", label: "الفيديوهات", icon: "play_circle" },
    { id: "notes", label: "المذكرات", icon: "menu_book" },
    { id: "exams", label: "الامتحانات", icon: "quiz" },
    { id: "assignments", label: "ارفع واجبك", icon: "add_a_photo" },
  ],
  secretary: [
    { id: "home", label: "لوحة الاستقبال", icon: "dashboard" },
    { id: "students", label: "الطلاب والنقل", icon: "school" },
    { id: "collection", label: "تحصيل بأمر", icon: "payments" },
    { id: "journal", label: "يومية النهاردة", icon: "receipt_long" },
    { id: "parents", label: "رسائل أولياء الأمور", icon: "phone_in_talk" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
  ],
  solo: [
    { id: "home", label: "لوحة شاملة", icon: "dashboard" },
    { id: "students", label: "الطلاب", icon: "school" },
    { id: "staff", label: "السكرتيرة والصلاحيات", icon: "support_agent" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
    { id: "content", label: "رفع الملفات", icon: "cloud_upload" },
    { id: "announcements", label: "الإعلانات", icon: "campaign" },
    { id: "exams", label: "امتحانات ونتائج", icon: "quiz" },
    { id: "assignments", label: "تسليمات الواجبات", icon: "assignment_turned_in" },
    { id: "collection", label: "التحصيل", icon: "payments" },
    { id: "journal", label: "اليومية والمصروفات", icon: "receipt_long" },
    { id: "parents", label: "رسائل أولياء الأمور", icon: "phone_in_talk" },
  ],
};
