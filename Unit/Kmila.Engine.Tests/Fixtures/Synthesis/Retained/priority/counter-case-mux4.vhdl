-- Contraejemplo: multiplexor 4:1 de 8 bits escrito con case sobre un selector binario; las opciones son mutuamente excluyentes (logica paralela), asi que la regla de cadena de prioridad no debe aplicar.
library ieee;
use ieee.std_logic_1164.all;

entity pr_case_mux4 is
  port (
    sel : in  std_logic_vector(1 downto 0);
    a   : in  std_logic_vector(7 downto 0);
    b   : in  std_logic_vector(7 downto 0);
    c   : in  std_logic_vector(7 downto 0);
    d   : in  std_logic_vector(7 downto 0);
    y   : out std_logic_vector(7 downto 0)
  );
end entity pr_case_mux4;

architecture rtl of pr_case_mux4 is
begin
  process (all)
  begin
    case sel is
      when "00"   => y <= a;
      when "01"   => y <= b;
      when "10"   => y <= c;
      when others => y <= d;
    end case;
  end process;
end architecture rtl;
