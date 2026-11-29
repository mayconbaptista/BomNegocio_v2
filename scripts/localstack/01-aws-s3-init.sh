#!/bin/sh

echo ">> Criando bucket 'catalog' no LocalStack..."

awslocal s3 mb s3://catalog

echo ">> Bucket 'catalog' criado com sucesso!"