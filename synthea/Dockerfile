# Synthea（架空の患者データ生成ツール）を動かすためのイメージ
FROM eclipse-temurin:21-jre

ADD https://github.com/synthetichealth/synthea/releases/download/master-branch-latest/synthea-with-dependencies.jar /opt/synthea/synthea.jar

WORKDIR /opt/synthea
ENTRYPOINT ["java", "-jar", "/opt/synthea/synthea.jar"]
