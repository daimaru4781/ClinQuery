# 開発用：Vite の開発サーバーを動かす（ソースはボリュームで共有し、保存すると画面に反映される）
FROM node:22-slim

WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .

EXPOSE 5173
CMD ["npm", "run", "dev"]
