import {
  Activity, Baby, Bean, Bone, Brain, Droplets, Ear, Eye, HandHeart, HeartPulse, MessageCircleHeart, PersonStanding,
  Ribbon, Salad, ScanLine, Smile, Stethoscope, Syringe, Venus, Wind, type LucideIcon,
} from 'lucide-react'

const details: Record<string, { icon: LucideIcon; about: string }> = {
  'Cardiology': { icon: HeartPulse, about: 'Chest pain, blood pressure and heart conditions' },
  'Dentistry': { icon: Smile, about: 'Tooth pain, gum problems and dental check-ups' },
  'Dermatology': { icon: HandHeart, about: 'Skin, hair and nail problems' },
  'ENT': { icon: Ear, about: 'Ear, nose, throat and hearing problems' },
  'Endocrinology': { icon: Activity, about: 'Diabetes, thyroid and hormone conditions' },
  'Gastroenterology': { icon: Salad, about: 'Stomach, liver and digestion problems' },
  'General Medicine': { icon: Stethoscope, about: 'Fever, infections and general check-ups' },
  'General Surgery': { icon: Syringe, about: 'Hernia, appendix, gallbladder and other surgery' },
  'Gynaecology & Obstetrics': { icon: Venus, about: 'Pregnancy care and women’s health' },
  'Nephrology': { icon: Bean, about: 'Kidney disease and dialysis advice' },
  'Neurology': { icon: Brain, about: 'Headache, seizures, stroke and nerve conditions' },
  'Oncology': { icon: Ribbon, about: 'Cancer diagnosis, treatment and follow-up' },
  'Ophthalmology': { icon: Eye, about: 'Eyesight, cataract and eye infections' },
  'Orthopaedics': { icon: Bone, about: 'Bone, joint, back and sports injuries' },
  'Paediatrics': { icon: Baby, about: 'Care for babies, children and teenagers' },
  'Physiotherapy': { icon: PersonStanding, about: 'Recovery from injury, surgery and long-term pain' },
  'Psychiatry': { icon: MessageCircleHeart, about: 'Anxiety, depression, sleep and mental health' },
  'Pulmonology': { icon: Wind, about: 'Asthma, long-lasting cough and breathing problems' },
  'Radiology': { icon: ScanLine, about: 'X-ray, ultrasound, CT and MRI advice' },
  'Urology': { icon: Droplets, about: 'Urinary, bladder and prostate problems' },
}

/** Departments added later still show, with a general icon and no description. */
export const departmentDetails = (name: string) => details[name] ?? { icon: Stethoscope, about: '' }
