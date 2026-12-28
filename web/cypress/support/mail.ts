type MessageList = {
  messages: { ID: string }[];
};

/** The link in the newest email to an address, from the local stack's mail catcher. */
export const lastLinkTo = (address: string) =>
{
  const mail = Cypress.expose('mail') as string;

  return cy
    .request<MessageList>(`${mail}/api/v1/search?query=${encodeURIComponent(`to:"${address}"`)}`)
    .then(({ body }) => cy.request<{ Text: string }>(`${mail}/api/v1/message/${body.messages[0].ID}`))
    .then(({ body }) => /https?:\/\/\S+#\S+/.exec(body.Text)![0]);
};
