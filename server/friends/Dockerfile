FROM node:22-alpine
USER node
WORKDIR /app
COPY --chown=node:node server.js privacy.js ./
ENV PORT=8787 HOST=0.0.0.0 BASE_PATH=/repairtown/api DATA_FILE=/data/friends.json TRUST_PROXY=1
EXPOSE 8787
CMD ["node", "server.js"]
