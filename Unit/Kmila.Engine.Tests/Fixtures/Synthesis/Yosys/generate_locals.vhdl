-- Signals declared in a for-generate body: each iteration has its own a and b (four 4-input parities).
entity generate_locals is
  port (x : in bit_vector(15 downto 0);
        y : out bit_vector(3 downto 0));
end generate_locals;
architecture rtl of generate_locals is
begin
  g: for i in 0 to 3 generate
    signal a, b : bit;
  begin
    a <= x(4*i) xor x(4*i+1);
    b <= x(4*i+2) xor x(4*i+3);
    y(i) <= a xor b;
  end generate;
end rtl;
