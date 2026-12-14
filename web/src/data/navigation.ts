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
    { id: "students", label: "الطلاب", icon: "school" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
    { id: "content", label: "رفع الملفات", icon: "cloud_upload" },
    { id: "collection", label: "التحصيل", icon: "payments" },
    { id: "staff", label: "المعلمون والصلاحيات", icon: "badge" },
    { id: "ai", label: "مساعد الـ AI", icon: "auto_awesome" },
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
    { id: "ai", label: "مساعد المدرس", icon: "auto_awesome" },
  ],
  student: [
    { id: "home", label: "الرئيسية", icon: "home" },
    { id: "videos", label: "الفيديوهات", icon: "play_circle" },
    { id: "notes", label: "المذكرات", icon: "menu_book" },
    { id: "exams", label: "الامتحانات", icon: "quiz" },
    { id: "assignments", label: "ارفع واجبك", icon: "add_a_photo" },
    { id: "ai", label: "مساعد المذاكرة", icon: "auto_awesome" },
  ],
  secretary: [
    { id: "home", label: "لوحة الاستقبال", icon: "dashboard" },
    { id: "collection", label: "تحصيل بأمر", icon: "payments" },
    { id: "journal", label: "يومية النهاردة", icon: "menu_book" },
    { id: "parents", label: "رسائل أولياء الأمور", icon: "phone_in_talk" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
  ],
  solo: [
    { id: "home", label: "لوحة شاملة", icon: "dashboard" },
    { id: "students", label: "الطلاب", icon: "school" },
    { id: "groups", label: "الصفوف والمجموعات", icon: "groups" },
    { id: "content", label: "رفع الملفات", icon: "cloud_upload" },
    { id: "announcements", label: "الإعلانات", icon: "campaign" },
    { id: "exams", label: "امتحانات ونتائج", icon: "quiz" },
    { id: "assignments", label: "تسليمات الواجبات", icon: "assignment_turned_in" },
    { id: "collection", label: "التحصيل", icon: "payments" },
    { id: "ai", label: "مساعد المدرس", icon: "auto_awesome" },
  ],
};
