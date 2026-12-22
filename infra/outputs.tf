output "website_url" {
  value = "https://${azurerm_linux_web_app.main.default_hostname}"
}

output "github_settings" {
  description = "Add these to the GitHub repository: Settings, Secrets and variables, Actions."
  value = {
    AZURE_CLIENT_ID       = azurerm_user_assigned_identity.github.client_id
    AZURE_TENANT_ID       = data.azurerm_client_config.current.tenant_id
    AZURE_SUBSCRIPTION_ID = var.subscription_id
    AZURE_WEBAPP_NAME     = azurerm_linux_web_app.main.name
  }
}
