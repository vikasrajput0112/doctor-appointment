variable "subscription_id" {
  description = "Azure subscription to create everything in."
  type        = string
}

variable "sql_admin_login" {
  description = "Sign-in name of the person running Terraform, who becomes the database administrator."
  type        = string
}

variable "name" {
  description = "Website name: https://NAME.azurewebsites.net. Must be unique in all of Azure. Other names start with it."
  type        = string
  default     = "doctor-appointment-app"

  validation {
    condition     = can(regex("^[a-z0-9][a-z0-9-]{1,38}[a-z0-9]$", var.name))
    error_message = "Use 3 to 40 lowercase letters, digits and hyphens, not starting or ending with a hyphen."
  }
}

variable "location" {
  description = "Azure region."
  type        = string
  default     = "centralindia"
}

variable "email_data_location" {
  description = "Where Azure Communication Services stores email data."
  type        = string
  default     = "India"
}

variable "github_repository" {
  description = "GitHub repository allowed to deploy from its main branch, as owner/name."
  type        = string
  default     = "vikasrajput0112/doctor-appointment"
}

variable "create_role_assignments" {
  description = "Let the website send email and GitHub deploy. Needs the Owner role; a Contributor must set this to false."
  type        = bool
  default     = true
}
