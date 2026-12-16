import type { Student } from "../types";

export const demoStudents: Student[] = [
  { id: "1001", name: "يوسف أحمد", group: "كيمياء ٣ث — أ", status: "مستحق" },
  { id: "1002", name: "ملك حسام", group: "عربي ٣ث", status: "مسدد" },
  { id: "1003", name: "كريم سعيد", group: "كيمياء ٣ث — أ", status: "متأخر" },
  { id: "1004", name: "عمر خالد", group: "عربي ٣ث", status: "مسدد" },
  { id: "1005", name: "مريم أشرف", group: "كيمياء ٣ث — أ", status: "مستحق" },
];

export const demoGroups = [
  { name: "كيمياء ٣ث — أ", teacher: "أ/ سامح نصر", students: 28, schedule: "سبت · ثلاثاء ٥:٠٠ م" },
  { name: "عربي ٣ث", teacher: "أ/ كمال الشيخ", students: 24, schedule: "أحد · أربعاء ٣:٠٠ م" },
  { name: "فيزياء ٣ث — أ", teacher: "بدون مدرس", students: 19, schedule: "اثنين · خميس ٦:٠٠ م" },
];

export const demoTeachers = [
  { name: "أ/ كمال الشيخ", subject: "لغة عربية", videos: 6, exams: 2, average: 78 },
  { name: "أ/ سامح نصر", subject: "كيمياء", videos: 9, exams: 3, average: 84 },
];
